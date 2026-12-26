using PisaDeck.Plugin;

namespace CeaselessCost;

public sealed class Tracker : IMatchPlugin
{
    const string CardId = "GDB_142";

    public IEnumerable<Mark> OnMatch(IReadOnlyList<Row> rows, MatchStats stats)
    {
        // Count actions for both players. Hand size also changes through
        // swaps, generation and returns, none of which are draws.
        int estimate = (int)Math.Max(0, 100L - stats.Drawn - stats.Played - stats.Destroyed);
        var observed = stats.Hand
            .Where(c => c.Id is CardId or "CORE_GDB_142" or "TB_World012" && c.Cost >= 0)
            .Select(c => c.Cost!.Value)
            .Distinct().Order().ToArray();
        string label = observed.Length == 0 ? $"预计 {estimate} 费" : $"{string.Join(" / ", observed)} 费";
        yield return new Mark(Area.Status, CardId, label);
    }
}
