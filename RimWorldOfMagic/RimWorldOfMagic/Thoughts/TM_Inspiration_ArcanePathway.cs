using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Verse;
using RimWorld;

namespace TorannMagic.Thoughts
{
    public class TM_Inspiration_ArcanePathway : Inspiration
    {
        public int mageIndex = 0;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look<int>(ref this.mageIndex, "mageIndex", 0, false);
        }

        private TraitDef ResolveTargetTrait()
        {
            var enabled = TM_Data.EnabledMagicTraits;
            if (enabled == null || enabled.Count == 0)
                return null;
            if (mageIndex < 0 || mageIndex >= enabled.Count)
                return null;
            return enabled[mageIndex];
        }

        public override string LetterText
        {
            get
            {
                TraitDef traitDef = ResolveTargetTrait();
                string label = traitDef?.degreeDatas?.FirstOrDefault()?.label ?? "TM_ArcanePathway".Translate().ToString();
                TaggedString taggedString = def.beginLetter.Formatted(pawn.LabelShortCap, label).AdjustedFor(pawn);
                if (!string.IsNullOrWhiteSpace(reason))
                {
                    taggedString = reason.Formatted(pawn.LabelCap, label.CapitalizeFirst(), pawn.Named("PAWN")).AdjustedFor(pawn) + "\n\n" + taggedString;
                }
                return taggedString;
            }
        }

        public override void PostStart(bool sendLetter = true)
        {
            mageIndex = TM_Calc.GetRandomAcceptableMagicClassIndex(pawn);
            if (mageIndex < 0)
            {
                End();
                return;
            }
            base.PostStart(sendLetter);
        }

        public override string InspectLine
        {
            get 
            {
                int numTicks = (int)((def.baseDurationDays - AgeDays) * 60000f);
                TraitDef traitDef = ResolveTargetTrait();
                string label = traitDef?.degreeDatas?.FirstOrDefault()?.label ?? "?";
                return def.baseInspectLine + " - " + label + " (" + "ExpiresIn".Translate() + ": " + numTicks.ToStringTicksToPeriod() + ")";
            }
        }

        protected override void SendBeginLetter()
        {
            if (!def.beginLetter.NullOrEmpty() && PawnUtility.ShouldSendNotificationAbout(pawn))
            {
                string text = (def.beginLetterLabel ?? ((string)def.LabelCap)).CapitalizeFirst() + ": " + pawn.LabelShortCap;
                Find.LetterStack.ReceiveLetter(text, LetterText, def.beginLetterDef, pawn);
            }
        }

        protected override void AddEndMessage()
        {
            if (!def.endMessage.NullOrEmpty() && PawnUtility.ShouldSendNotificationAbout(pawn))
            {
                TraitDef traitDef = ResolveTargetTrait();
                string label = traitDef?.degreeDatas?.FirstOrDefault()?.label ?? "?";
                Messages.Message(def.endMessage.Formatted(pawn.LabelCap, label, pawn.Named("PAWN")).AdjustedFor(pawn), pawn, MessageTypeDefOf.NeutralEvent);
            }
        }
    }
}
