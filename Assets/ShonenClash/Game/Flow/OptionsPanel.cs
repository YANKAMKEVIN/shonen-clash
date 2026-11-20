using System.Globalization;
using ShonenClash.Core.Progression;
using ShonenClash.Game.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace ShonenClash.Game.Flow
{
    /// <summary>
    /// Écran Options : vibration (avec un bouton TESTER qui fait sentir trois intensités), taille des boutons et disposition pour gaucher (avec aperçu), volume des effets, musique,
    /// difficulté de l'histoire, fps, réinitialisation.
    /// Les valeurs sont écrites dans <c>PlayerProfile.Options</c> (sauvegardées par <see cref="MenuBootstrap.SaveProfile"/>)
    /// et recopiées dans <see cref="GameSession"/> / <see cref="AudioDirector"/> par <see cref="MenuBootstrap.ApplyOptions"/>.
    /// </summary>
    public static class OptionsPanel
    {
        const float PreviewBase = 150f;

        static UiToggle _vibration, _fps, _leftHanded;
        static UiSlider _buttonSize, _volume, _music;
        static UiChoice _storyDifficulty;
        static UiButton _vibrationTest;
        static RectTransform _previewDisc;
        static Text _previewCaption;
        static RectTransform _previewIcon;

        public static GameObject Build(RectTransform container)
        {
            RectTransform root = UiKit.Stretch(container, "Options");

            Text title = UiKit.Title(root, "Title", "OPTIONS", 70, UiKit.TextMain, TextAnchor.MiddleLeft);
            title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = new Vector2(0.7f, 1f);
            title.rectTransform.offsetMin = new Vector2(340f, -128f); title.rectTransform.offsetMax = new Vector2(0f, -20f);

            UiList list = UiKit.ScrollList(root, "List", 14f, 6f);
            RectTransform lr = (RectTransform)list.Scroll.transform;
            lr.anchorMin = new Vector2(0.12f, 0f); lr.anchorMax = new Vector2(0.88f, 1f);
            lr.offsetMin = new Vector2(0f, 12f); lr.offsetMax = new Vector2(0f, -140f);

            PlayerOptions o = MenuBootstrap.Profile.Options;

            // Vibration : l'interrupteur à gauche, TESTER à droite (trois impulsions croissantes, voir Haptics.Test).
            RectTransform vibrationRow = list.AddItem("Vibration", 96f);
            _vibration = UiKit.Toggle(vibrationRow, "Toggle", "VIBRATION", o.VibrationEnabled, v =>
            {
                MenuBootstrap.Profile.Options.VibrationEnabled = v;
                MenuBootstrap.ApplyOptions();
                MenuBootstrap.SaveProfile();
                if (_vibrationTest != null) _vibrationTest.SetInteractable(v);
            });
            StretchFull(_vibration.Rect);
            _vibration.Rect.anchorMax = new Vector2(0.78f, 1f);
            _vibrationTest = UiKit.Button(vibrationRow, "Test", "TESTER", UiKit.Neutral, ShonenClash.Game.Combat.Haptics.Test, 32);
            _vibrationTest.Rect.anchorMin = new Vector2(0.78f, 0f); _vibrationTest.Rect.anchorMax = Vector2.one;
            _vibrationTest.Rect.offsetMin = new Vector2(12f, 0f); _vibrationTest.Rect.offsetMax = Vector2.zero;
            _vibrationTest.SetInteractable(o.VibrationEnabled);

            _buttonSize = UiKit.Slider(list.AddItem("ButtonSize", 96f), "Slider", "TAILLE DES BOUTONS", 16f, 26f, Mathf.Round(o.ButtonScale * 20f), true,
                v => "x" + (v / 20f).ToString("0.00", CultureInfo.InvariantCulture),
                v =>
                {
                    MenuBootstrap.Profile.Options.ButtonScale = v / 20f;
                    MenuBootstrap.ApplyOptions();
                    MenuBootstrap.MarkProfileDirty();
                    ApplyPreview();
                },
                MenuBootstrap.SaveProfile);
            StretchFull(_buttonSize.Row);

            _leftHanded = UiKit.Toggle(list.AddItem("LeftHanded", 96f), "Toggle", "BOUTONS À GAUCHE", o.ButtonsOnLeft, v =>
            {
                MenuBootstrap.Profile.Options.ButtonsOnLeft = v;
                MenuBootstrap.ApplyOptions();
                MenuBootstrap.SaveProfile();
                ApplyPreview();
            });
            StretchFull(_leftHanded.Rect);

            BuildPreview(list.AddItem("Preview", 210f));

            _volume = UiKit.Slider(list.AddItem("Volume", 96f), "Slider", "EFFETS SONORES", 0f, 100f, Mathf.Round(o.SfxVolume * 100f), true,
                v => ((int)v).ToString(CultureInfo.InvariantCulture) + " %",
                v =>
                {
                    MenuBootstrap.Profile.Options.SfxVolume = v / 100f;
                    MenuBootstrap.ApplyOptions();
                    MenuBootstrap.MarkProfileDirty();
                },
                () =>
                {
                    MenuBootstrap.SaveProfile();
                    AudioDirector.Sfx(SfxId.UiConfirm, 1f, 0f);   // écoute du nouveau volume
                });
            StretchFull(_volume.Row);

            _music = UiKit.Slider(list.AddItem("Musique", 96f), "Slider", "MUSIQUE", 0f, 100f, Mathf.Round(o.MusicVolume * 100f), true,
                v => ((int)v).ToString(CultureInfo.InvariantCulture) + " %",
                v =>
                {
                    MenuBootstrap.Profile.Options.MusicVolume = v / 100f;
                    MenuBootstrap.ApplyOptions();
                    MenuBootstrap.MarkProfileDirty();
                },
                () => MenuBootstrap.SaveProfile());
            StretchFull(_music.Row);

            // Difficulté du mode histoire (PV et dégâts des adversaires, appliqués par StoryRunner).
            Image diffRow = UiKit.Panel9(list.AddItem("StoryDifficulty", 96f), "Row", UiKit.PanelLight);
            StretchFull(diffRow.rectTransform);
            Text diffCap = UiKit.Label(diffRow.transform, "Caption", "DIFFICULTÉ HISTOIRE", 34, TextAnchor.MiddleLeft, UiKit.TextMain, FontStyle.Bold);
            diffCap.rectTransform.anchorMax = new Vector2(0.4f, 1f); diffCap.rectTransform.offsetMin = new Vector2(28f, 0f);
            _storyDifficulty = UiKit.Choice(diffRow.transform, "Choice", new[] { "FACILE", "NORMAL", "DIFFICILE" }, (int)o.StoryDifficulty, i =>
            {
                MenuBootstrap.Profile.Options.StoryDifficulty = (StoryDifficulty)i;
                MenuBootstrap.SaveProfile();
            }, 30);
            _storyDifficulty.Rect.anchorMin = new Vector2(0.4f, 0f); _storyDifficulty.Rect.anchorMax = Vector2.one;
            _storyDifficulty.Rect.offsetMin = Vector2.zero; _storyDifficulty.Rect.offsetMax = Vector2.zero;

            _fps = UiKit.Toggle(list.AddItem("Fps", 96f), "Toggle", "AFFICHER LES FPS", GameSession.ShowFps, v =>
            {
                GameSession.ShowFps = v;
                MenuPrefs.Save();
            });
            StretchFull(_fps.Rect);

            UiButton reset = UiKit.Button(list.AddItem("Reset", 104f), "Reset", "RÉINITIALISER LA PROGRESSION", UiKit.Danger, AskReset, 36);
            StretchFull(reset.Rect);

            ApplyPreview();
            return root.gameObject;
        }

        static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        static void BuildPreview(RectTransform item)
        {
            Image bg = UiKit.Panel9(item, "Preview", UiKit.Panel, true, UiKit.Cyan);
            StretchFull(bg.rectTransform);
            _previewCaption = UiKit.Label(bg.transform, "Caption", string.Empty, 28, TextAnchor.MiddleLeft, UiKit.TextDim);

            Image disc = UiKit.Disc(bg.transform, "Disc", new Color(0.95f, 0.3f, 0.2f, 0.85f), PreviewBase);
            _previewDisc = disc.rectTransform;
            _previewDisc.anchorMin = new Vector2(1f, 0.5f); _previewDisc.anchorMax = new Vector2(1f, 0.5f);
            _previewDisc.pivot = new Vector2(1f, 0.5f); _previewDisc.anchoredPosition = new Vector2(-60f, 0f);
            // Même pictogramme que le bouton d'attaque du combat.
            Image icon = UiKit.Disc(disc.transform, "Icon", Color.white, PreviewBase * 0.56f);
            icon.sprite = ShonenClash.Game.Ui.HudKit.Icon(ShonenClash.Core.Ux.ActionIcon.Fist);
            _previewIcon = icon.rectTransform;
        }

        static void ApplyPreview()
        {
            if (_previewDisc == null) return;
            PlayerOptions o = MenuBootstrap.Profile.Options;
            float s = o.ButtonScale;
            float size = PreviewBase * s;
            _previewDisc.sizeDelta = new Vector2(size, size);
            _previewIcon.sizeDelta = new Vector2(size, size) * 0.56f;

            // Le bouton d'aperçu se place du côté où seront les boutons de combat ; la légende prend l'autre côté.
            bool left = o.ButtonsOnLeft;
            float x = left ? 0f : 1f;
            _previewDisc.anchorMin = new Vector2(x, 0.5f); _previewDisc.anchorMax = new Vector2(x, 0.5f);
            _previewDisc.pivot = new Vector2(x, 0.5f); _previewDisc.anchoredPosition = new Vector2(left ? 60f : -60f, 0f);
            _previewCaption.text = "APERÇU DES BOUTONS DE COMBAT\n(attaque à la taille choisie, boutons à " + (left ? "gauche" : "droite") + ", stick à " + (left ? "droite" : "gauche") + ")";
            _previewCaption.alignment = left ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            _previewCaption.rectTransform.offsetMin = new Vector2(left ? 330f : 28f, 0f);
            _previewCaption.rectTransform.offsetMax = new Vector2(left ? -28f : -330f, 0f);
        }

        /// <summary>Resynchronise les contrôles avec le profil (après une réinitialisation ou un retour sur l'écran).</summary>
        public static void OnShown()
        {
            if (_vibration == null) return;
            PlayerOptions o = MenuBootstrap.Profile.Options;
            _vibration.SetValue(o.VibrationEnabled);
            if (_vibrationTest != null) _vibrationTest.SetInteractable(o.VibrationEnabled);
            _buttonSize.SetValue(Mathf.Round(o.ButtonScale * 20f), false);
            if (_leftHanded != null) _leftHanded.SetValue(o.ButtonsOnLeft);
            _volume.SetValue(Mathf.Round(o.SfxVolume * 100f), false);
            _music.SetValue(Mathf.Round(o.MusicVolume * 100f), false);
            if (_storyDifficulty != null) _storyDifficulty.SetValue((int)o.StoryDifficulty);
            _fps.SetValue(GameSession.ShowFps);
            ApplyPreview();
            MenuBootstrap.SetBackgroundAccent(UiKit.Accent);
        }

        // ------------------------------------------------------------------ réinitialisation (double confirmation)

        static void AskReset()
        {
            UiModal.Show(MenuBootstrap.OverlayRoot, "RÉINITIALISER ?",
                "Ton niveau, tes compétences et ta progression\ndans l'histoire seront effacés.",
                UiKit.Gold,
                new UiModalButton("ANNULER", UiKit.Neutral, null),
                new UiModalButton("CONTINUER", UiKit.Danger, AskResetAgain));
        }

        static void AskResetAgain()
        {
            UiModal.Show(MenuBootstrap.OverlayRoot, "DERNIÈRE CHANCE",
                "Cette action est définitive.\nTout effacer et repartir de zéro ?",
                UiKit.Danger,
                new UiModalButton("NON, GARDER", UiKit.Neutral, null),
                new UiModalButton("OUI, TOUT EFFACER", UiKit.Danger, DoReset));
        }

        static void DoReset()
        {
            MenuBootstrap.ResetProfile();
            OnShown();
            UiKit.Toast(MenuBootstrap.OverlayRoot, "Progression réinitialisée.");
        }
    }
}
