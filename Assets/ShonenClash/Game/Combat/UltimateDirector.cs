using ShonenClash.Core;
using ShonenClash.Game.Art;
using ShonenClash.Game.Audio;
using ShonenClash.Game.Visual;
using Unity.Cinemachine;
using UnityEngine;

namespace ShonenClash.Game.Combat
{
    /// <summary>
    /// Mise en scène de la cinématique d'ultime (GDD 8.1, 9.7) : bandeau au nom de l'ultime, plan rapproché sur l'attaquant,
    /// travelling vers la cible, plan d'impact avec flash blanc et ralenti, puis retour à la caméra de combat.
    ///
    /// Choix : <b>séquenceur maison</b> plutôt que Timeline. Le séquenceur est piloté par la progression du noyau
    /// (<c>MatchModel.CinematicProgress</c>, ou l'état reçu de l'hôte en PvP) : la durée est exactement
    /// <c>CinematicDuration</c>, la pause gèle la séquence, et le client réseau la rejoue à l'identique.
    /// Timeline aurait demandé une référence d'assembly supplémentaire (Unity.Timeline, absente de ShonenClash.Game) et des
    /// pistes personnalisées pour piloter un rig procédural sans Animator : sans gain ici.
    ///
    /// Le ralenti (<c>Time.timeScale</c> &lt; 1) ne touche que le rendu (animations, VFX) : pendant la cinématique la
    /// simulation est gelée par le noyau, et <see cref="MatchManager"/> l'avance en temps réel.
    /// </summary>
    public sealed class UltimateDirector : MonoBehaviour
    {
        // Découpage de la séquence en fraction de la durée.
        const float ShotTravel = 0.30f;   // plan rapproché → travelling
        const float ShotImpact = 0.58f;   // travelling → impact (flash blanc)
        const float ShotReturn = 0.90f;   // impact → retour à la caméra de combat

        MatchManager _match;
        ArenaCamera _arena;
        CinemachineCamera _cm;
        EnergyBeam _beam;

        bool _playing;
        int _owner = -1;
        string _techniqueId;
        float _progress;
        float _savedTimeScale = 1f;
        int _shot = -1;
        float _nextImpulse;
        float _nextWave;

        // État externe (client PvP).
        bool _useExternal;
        bool _extActive;
        int _extOwner;
        string _extTechnique;
        float _extTime, _extDuration;

        /// <summary>Vrai pendant toute la séquence.</summary>
        public bool IsPlaying => _playing;
        /// <summary>Nombre de cinématiques jouées depuis le début du set (autotest).</summary>
        public int PlayedCount { get; private set; }

        public static UltimateDirector Create(MatchManager match, ArenaCamera arena, Material fallbackLit)
        {
            var go = new GameObject("UltimateDirector");
            var d = go.AddComponent<UltimateDirector>();
            d._match = match;
            d._arena = arena;

            var cmGo = new GameObject("CM Ultime");
            cmGo.transform.SetParent(go.transform, false);
            d._cm = cmGo.AddComponent<CinemachineCamera>();
            d._cm.Priority = 50;
            d._cm.Lens.FieldOfView = 40f;
            cmGo.SetActive(false);

            d._beam = EnergyBeam.Create(Color.white, Color.white, 2.2f, fallbackLit, go.transform);
            return d;
        }

        /// <summary>Client PvP : fournit l'état de cinématique reçu de l'hôte (remplace la lecture du modèle local).</summary>
        public void SetExternalState(bool active, int owner, string techniqueId, float time, float duration)
        {
            _useExternal = true;
            _extActive = active;
            _extOwner = owner;
            _extTechnique = techniqueId;
            _extTime = time;
            _extDuration = duration;
        }

        /// <summary>Revient à la lecture du modèle local.</summary>
        public void ClearExternalState() { _useExternal = false; }

        /// <summary>Appelé chaque frame par MatchManager, après les ticks.</summary>
        public void Tick()
        {
            bool active;
            int owner;
            string techId;
            float progress;
            if (_useExternal)
            {
                active = _extActive;
                owner = _extOwner;
                techId = _extTechnique;
                progress = _extDuration > 0f ? Mathf.Clamp01(_extTime / _extDuration) : 0f;
            }
            else
            {
                MatchModel m = _match != null ? _match.Model : null;
                active = m != null && m.CinematicActive;
                owner = m != null ? m.CinematicOwner : -1;
                techId = m != null ? m.CinematicTechniqueId : null;
                progress = m != null ? m.CinematicProgress : 0f;
            }

            if (active && !_playing && owner >= 0) Begin(owner, techId);
            if (!_playing) return;
            if (!active) { End(); return; }
            _progress = progress;
            Play();
        }

        // ------------------------------------------------------------------ séquence

        void Begin(int owner, string techniqueId)
        {
            _playing = true;
            ShonenClash.Game.Audio.MusicDirector.Duck(true);
            _owner = owner;
            _techniqueId = techniqueId;
            _progress = 0f;
            _shot = -1;
            _nextImpulse = ShotImpact;
            _nextWave = ShotTravel;
            _savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            PlayedCount++;

            FighterController att = Attacker, vic = Victim;
            if (att != null) att.SetCinematicOverride(true, MannequinAction.UltimateCharge, true);
            // La victime garde sa pose gelée jusqu'à l'impact (plan 2), puis encaisse.

            TechniqueDef tech = att != null && att.Model != null && att.Model.Ultimate != null && att.Model.Ultimate.Id == techniqueId
                ? att.Model.Ultimate : Roster.FindTechnique(techniqueId);
            string name = tech != null && !string.IsNullOrEmpty(tech.DisplayName) ? tech.DisplayName : "ULTIME";
            HudController hud = _match != null ? _match.Hud : null;
            if (hud != null)
            {
                hud.SetCinematicMode(true);
                hud.ShowUltimateBanner(name, att != null ? att.DisplayName : string.Empty, att != null ? att.UiColor : Color.white, 1.6f);
            }
            AudioDirector.Sfx(SfxId.UltimateStart, 1f, 0f);
            AudioDirector.Sfx(SfxId.EnergyCharge, 0.8f, 0f);

            if (_cm != null)
            {
                PlaceCloseUp(0f);
                _cm.gameObject.SetActive(true);
            }
        }

        void Play()
        {
            FighterController att = Attacker, vic = Victim;
            if (att == null || vic == null) return;
            float p = _progress;
            int shot = p < ShotTravel ? 0 : p < ShotImpact ? 1 : p < ShotReturn ? 2 : 3;
            if (shot != _shot) EnterShot(shot, att, vic);

            switch (shot)
            {
                case 0:
                    PlaceCloseUp(p / ShotTravel);
                    SetTimeScale(1f);
                    break;
                case 1:
                    PlaceTravel((p - ShotTravel) / (ShotImpact - ShotTravel), att, vic);
                    SetTimeScale(0.6f);
                    if (_beam != null && _beam.IsFiring) _beam.SetPose(att.HandPosition, vic.ChestPosition - att.HandPosition);
                    if (TechniqueKindOfCurrent() == TechniqueKind.Zone && p >= _nextWave)
                    {
                        _nextWave += 0.08f;
                        if (HitVfx.Instance != null) HitVfx.Instance.Shockwave(att.transform.position, att.EnergyColor, 5.5f, 0.5f);
                    }
                    break;
                case 2:
                {
                    float t = (p - ShotImpact) / (ShotReturn - ShotImpact);
                    PlaceImpact(t, att, vic);
                    SetTimeScale(Mathf.Lerp(0.35f, 1f, t * t));
                    if (_beam != null && _beam.IsFiring) _beam.SetPose(att.HandPosition, vic.ChestPosition - att.HandPosition);
                    if (p >= _nextImpulse)
                    {
                        _nextImpulse += 0.07f;
                        vic.NotifyHit(false, 1f);
                        if (HitVfx.Instance != null)
                            HitVfx.Instance.Flash(vic.ChestPosition + Random.insideUnitSphere * 0.4f, CombatPalette.CoreOf(att.EnergyColor), 1.8f);
                    }
                    break;
                }
                default:
                    SetTimeScale(1f);
                    break;
            }
        }

        void EnterShot(int shot, FighterController att, FighterController vic)
        {
            _shot = shot;
            HudController hud = _match != null ? _match.Hud : null;
            switch (shot)
            {
                case 1:
                    att.SetCinematicOverride(true, MannequinAction.UltimateRelease, true);
                    if (_beam != null && TechniqueKindOfCurrent() == TechniqueKind.Projectile)
                    {
                        _beam.SetColors(att.EnergyColor, CombatPalette.CoreOf(att.EnergyColor));
                        Vector3 from = att.HandPosition;
                        Vector3 dir = vic.ChestPosition - from;
                        _beam.Fire(from, dir, dir.magnitude + 0.5f, 0.55f, 30f);
                    }
                    AudioDirector.Sfx(SfxId.ProjectileFire, 1f, 0f);
                    break;
                case 2:
                    if (hud != null) hud.Flash(Color.white, 0.3f);
                    vic.SetCinematicOverride(true, MannequinAction.Hit, false);
                    vic.NotifyHit(false, 1f);
                    if (HitVfx.Instance != null)
                    {
                        HitVfx.Instance.Flash(vic.ChestPosition, Color.white, 4f, 0.35f);
                        HitVfx.Instance.Shockwave(vic.transform.position, att.EnergyColor, 6f, 0.7f);
                        HitVfx.Instance.Onomatopoeia(vic.ChestPosition + Vector3.up * 0.9f, OnomatopoeiaKind.Doom,
                            CombatPalette.CoreOf(att.EnergyColor), 1.8f);
                    }
                    AudioDirector.Sfx(SfxId.HeavyHit, 1f, 0f);
                    if (_match != null && _match.IsLocalSlot(vic.Slot)) Haptics.Play(ShonenClash.Core.Ux.HapticEvent.UltimateImpact);
                    // Impact : gel bref puis secousse (rendu seulement, la cinématique suit le temps du noyau).
                    if (FeelDirector.Instance != null)
                    {
                        FeelDirector.Instance.HitStop(FeelSettings.HitStopMax);
                        FeelDirector.Instance.Shake(0.7f);
                    }
                    break;
                case 3:
                    if (_beam != null) _beam.Stop();
                    if (_cm != null) _cm.gameObject.SetActive(false);   // le cerveau fond vers la caméra de combat
                    if (hud != null) hud.SetCinematicMode(false);
                    break;
            }
        }

        void End()
        {
            _playing = false;
            ShonenClash.Game.Audio.MusicDirector.Duck(false);
            _shot = -1;
            Time.timeScale = _savedTimeScale;
            if (_beam != null) _beam.Stop();
            if (_cm != null && _cm.gameObject.activeSelf) _cm.gameObject.SetActive(false);
            FighterController att = Attacker, vic = Victim;
            if (att != null) att.SetCinematicOverride(false);
            if (vic != null) vic.SetCinematicOverride(false);
            HudController hud = _match != null ? _match.Hud : null;
            if (hud != null) hud.SetCinematicMode(false);
            _owner = -1;
        }

        void OnDisable()
        {
            // Sécurité : ne jamais laisser le jeu au ralenti (scène rechargée en pleine cinématique).
            if (_playing) Time.timeScale = _savedTimeScale;
            _playing = false;
        }

        void SetTimeScale(float factor)
        {
            if (_match != null && _match.IsPaused) return;
            Time.timeScale = _savedTimeScale * factor;
        }

        TechniqueKind TechniqueKindOfCurrent()
        {
            FighterController att = Attacker;
            if (att != null && att.Model != null && att.Model.Ultimate != null && att.Model.Ultimate.Id == _techniqueId)
                return att.Model.Ultimate.Kind;
            return MannequinActionMapper.TechniqueKindOf(_techniqueId);
        }

        FighterController Attacker => _match == null || _owner < 0 ? null : _match.Get(_owner);
        FighterController Victim => _match == null || _owner < 0 ? null : _match.Get(1 - _owner);

        // ------------------------------------------------------------------ placement de la caméra d'ultime

        void PlaceCloseUp(float t)
        {
            FighterController att = Attacker;
            if (att == null || _cm == null) return;
            Vector3 fwd = Flat(att.transform.forward);
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float h = att.Height;
            Vector3 from = att.transform.position + fwd * 2.3f + right * 1.0f + Vector3.up * (h * 0.85f);
            Vector3 to = att.transform.position + fwd * 1.55f + right * 0.55f + Vector3.up * (h * 0.82f);
            Vector3 look = att.transform.position + Vector3.up * (h * 0.75f);
            Place(Vector3.Lerp(from, to, Smooth(t)), look, 38f);
        }

        void PlaceTravel(float t, FighterController att, FighterController vic)
        {
            Vector3 toVic = Flat(vic.transform.position - att.transform.position);
            float d = Mathf.Max(1f, Vector3.Distance(att.transform.position, vic.transform.position));
            Vector3 right = Vector3.Cross(Vector3.up, toVic);
            Vector3 from = att.transform.position - toVic * 2.2f + right * 1.1f + Vector3.up * 1.9f;
            Vector3 to = att.transform.position + toVic * (d * 0.45f) + right * 1.8f + Vector3.up * 1.4f;
            Vector3 look = Vector3.Lerp(att.ChestPosition, vic.ChestPosition, Mathf.Lerp(0.55f, 0.9f, t));
            Place(Vector3.Lerp(from, to, Smooth(t)), look, 50f);
        }

        void PlaceImpact(float t, FighterController att, FighterController vic)
        {
            Vector3 toVic = Flat(vic.transform.position - att.transform.position);
            Vector3 right = Vector3.Cross(Vector3.up, toVic);
            Vector3 basePos = vic.transform.position + right * 3.4f - toVic * 0.8f + Vector3.up * 1.3f;
            Vector3 pos = Vector3.Lerp(basePos, basePos + right * 0.8f + Vector3.up * 0.3f, t);
            float shake = (1f - t) * 0.12f;
            pos += new Vector3(Mathf.Sin(Time.unscaledTime * 53f), Mathf.Sin(Time.unscaledTime * 61f + 1f), 0f) * shake;
            Place(pos, vic.transform.position + Vector3.up * (vic.Height * 0.55f), 46f);
        }

        void Place(Vector3 position, Vector3 lookAt, float fov)
        {
            Transform tr = _cm.transform;
            Vector3 dir = lookAt - position;
            tr.SetPositionAndRotation(position, dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir, Vector3.up) : tr.rotation);
            _cm.Lens.FieldOfView = fov;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            float m = v.magnitude;
            return m > 1e-4f ? v / m : Vector3.forward;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
