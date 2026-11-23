using NUnit.Framework;
using ShonenClash.Core;
using ShonenClash.Core.Ux;

namespace ShonenClash.Tests
{
    /// <summary>Aide-mémoire des commandes de la pause (Core/Ux/CommandSheet).</summary>
    public class UxCommandSheetTests
    {
        [Test]
        public void Gestures_CoverTheHiddenMechanics_AndFitTheLayout()
        {
            CommandEntry[] g = CommandSheet.Gestures(25f);
            string all = "";
            foreach (CommandEntry e in g)
            {
                Assert.That(e.Input.Length, Is.InRange(1, CommandSheet.MaxInputLength), e.Input);
                Assert.That(e.Effect.Length, Is.InRange(1, CommandSheet.MaxEffectLength), e.Effect);
                all += e.Input + "|" + e.Effect + "\n";
            }
            Assert.That(all, Does.Contain("Coup lourd").And.Contain("Substitution").And.Contain("Garde parfaite"));
            Assert.That(all, Does.Contain("ATK maintenu").And.Contain("25 d'énergie"));
        }

        [Test]
        public void Ki_charge_has_its_own_button_in_the_sheet()
        {
            Assert.That(CommandSheet.ChargeButton, Is.EqualTo("KI"));
            CommandEntry ki = default;
            foreach (CommandEntry e in CommandSheet.Gestures(25f)) if (e.Input.StartsWith(CommandSheet.ChargeButton)) ki = e;
            Assert.That(ki.Input, Is.EqualTo("KI maintenu"), "bouton dédié, pas GARDE + stick");
            Assert.That(ki.Effect, Does.Contain("énergie").And.Contain("vulnérable"));
        }

        [Test]
        public void Substitution_ShowsTheRealCostOfTheFighter()
        {
            float cost = Roster.Get(Roster.Kevin).Stats.SubstituteEnergyCost;
            string all = "";
            foreach (CommandEntry e in CommandSheet.Gestures(cost)) all += e.Effect;
            Assert.That(all, Does.Contain(((int)cost) + " d'énergie"));
        }

        [Test]
        public void Techniques_OfEveryPlayableFighter_GiveNameKindAndCost_WithinTheLayout()
        {
            foreach (CharacterData c in Roster.Playable)
            {
                FighterModel m = c.CreateFighter(new Planar(0f, 0f));
                TechniqueDef[] defs = c.DefaultTechniques;
                for (int slot = 0; slot < defs.Length; slot++)
                {
                    CommandEntry e = CommandSheet.Technique(slot, defs[slot], m.TechniqueCost(defs[slot]));
                    Assert.That(e.Input, Is.EqualTo("T" + (slot + 1)));
                    if (defs[slot] == null) { Assert.That(e.Effect, Is.EqualTo("Emplacement vide")); continue; }
                    Assert.That(e.Effect, Does.StartWith(defs[slot].DisplayName));
                    Assert.That(e.Effect, Does.Contain(CommandSheet.KindLabel(defs[slot].Kind)).And.EndWith(" d'énergie"));
                    Assert.That(e.Effect.Length, Is.LessThanOrEqualTo(CommandSheet.MaxEffectLength + 8), c.Id + " : " + e.Effect);
                }
            }
        }

        [Test]
        public void KindLabels_AreDistinct()
        {
            Assert.That(CommandSheet.KindLabel(TechniqueKind.Projectile), Is.EqualTo("projectile"));
            Assert.That(CommandSheet.KindLabel(TechniqueKind.Zone), Is.EqualTo("zone"));
            Assert.That(CommandSheet.KindLabel(TechniqueKind.Rush), Is.EqualTo("ruée"));
        }
    }
}
