using Verse;

namespace TorannMagic.ClassProgression
{
    // Health-tab projection only. Removing a marker cannot remove a class.
    public sealed class Hediff_ClassDiscipline : Hediff
    {
        public string profileId;
        public override string LabelBase => profileId == "rwom.necromancer" && ClassIdentity.IsLich(pawn)
            ? DisciplineTraitEffects.SafeDegreeData(TorannMagicDefOf.Lich)?.label ?? ClassIdentity.DisciplineLabel(profileId)
            : ClassIdentity.Component(pawn)?.State?.Find(profileId) is DisciplineProgress path
                ? ClassIdentity.DisplayLabel(path) : ClassIdentity.DisciplineLabel(profileId);
        public override string TipStringExtra
        {
            get
            {
                var progress = ClassIdentity.Component(pawn)?.State?.Find(profileId);
                if (progress == null) return base.TipStringExtra;
                string stage = ("TM_ProgressionStage_" + progress.Stage).Translate();
                bool? magic = progress.Domain == DisciplineDomain.Magic ? true :
                    progress.Domain == DisciplineDomain.Might ? false : null;
                string lineage = ClassLineages.Describe(pawn, magic);
                if (lineage.Length > 0) stage += "\n\n" + lineage;
                if (profileId == "rwom.wanderer")
                    foreach (var passive in PortableClassPassives.Learned(pawn))
                        stage += "\n" + passive.LabelCap;
                string effects = string.Join("\n", DisciplineTraitEffects.DescribeDiscipline(pawn, progress));
                return effects.Length == 0 ? stage : stage + "\n\n" + "TM_ClassEffectsTitle".Translate() + "\n" + effects;
            }
        }
        public override bool TryMergeWith(Hediff other) => false;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref profileId, "TM_disciplineId");
        }
    }
}
