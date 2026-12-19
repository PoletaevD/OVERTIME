namespace Overtime
{
    internal enum LinkDisplay { None, Paired, Available, Active }

    internal static class RunLinkPresentation
    {
        internal static LinkDisplay Read(RunUpgradeState build, UpgradeId id, out ProtocolLink bonus, out string partner)
        {
            foreach(var link in ProtocolCircuits.Links)
            {
                if (!link.HasBonus || (link.A != id && link.B != id)) continue;
                var other=link.A==id ? link.B : link.A;
                bonus=link;partner=build.CatalogDefinition(other)?.Title ?? other.ToString();
                if (build.LinkActive(link)) return LinkDisplay.Active;
                return build.WouldComplete(id,link) ? LinkDisplay.Available : LinkDisplay.Paired;
            }
            bonus=null;partner=string.Empty;
            return LinkDisplay.None;
        }
    }
}
