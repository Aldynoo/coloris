namespace Coloris.Core;

public sealed class Bag
{
    private readonly Func<double> _rng;
    private List<PieceType> _bag = [];

    public Bag(Func<double> rng) => _rng = rng;

    public PieceType Next()
    {
        if (_bag.Count == 0)
            Refill();
        var piece = _bag[^1];
        _bag.RemoveAt(_bag.Count - 1);
        return piece;
    }

    public void Preload(IReadOnlyList<PieceType> queue)
    {
        _bag = [.. queue];
        _bag.Reverse();
    }

    private void Refill()
    {
        var next = Rules.PieceTypes.ToList();
        for (var i = next.Count - 1; i > 0; i--)
        {
            var j = (int)Math.Floor(_rng() * (i + 1));
            (next[i], next[j]) = (next[j], next[i]);
        }

        _bag = next;
    }
}
