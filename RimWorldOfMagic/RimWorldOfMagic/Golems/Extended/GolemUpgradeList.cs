namespace TorannMagic.Golems.Extended
{
    // Golem and workstation tabs list every upgrade as level/max, 0/x included (RoM listed only installed ones)
    public static class GolemUpgradeList
    {
        public static bool Shows(TM_GolemUpgrade gu) => gu != null && gu.currentLevel >= 0;
    }
}
