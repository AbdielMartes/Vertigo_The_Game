using System.Security.Cryptography;
using Vertigo.Contracts.Models;

namespace Vertigo.Server.Game.Matches.Models;

internal sealed class MatchDeck
{
    public const int ModuleCount = MatchBoardLimits.MaximumModule - MatchBoardLimits.OpeningModule;
    public const int InitialHandSize = 10;

    private readonly Queue<int> _remaining;
    private readonly HashSet<int> _retired = new();

    public int RemainingCount => _remaining.Count;

    public MatchDeck() : this(Shuffle(RandomNumberGenerator.GetInt32, useLegacyRules: false))
    {
    }

    internal MatchDeck(IEnumerable<int> orderedModules)
    {
        _remaining = new Queue<int>(orderedModules);
    }

    internal static int[] Shuffle(Func<int, int> choose, bool useLegacyRules)
    {
        int first = useLegacyRules ? MatchBoardLimits.OpeningModule : MatchBoardLimits.OpeningModule + 1;
        int[] cards = Enumerable.Range(first, MatchBoardLimits.MaximumModule - first + 1).ToArray();
        for (int index = cards.Length - 1; index > 0; index--)
        {
            int selected = choose(index + 1);
            (cards[index], cards[selected]) = (cards[selected], cards[index]);
        }

        return cards;
    }

    public int Exchange(int module)
    {
        if (_remaining.Count == 0 || !_retired.Add(module))
        {
            throw new InvalidOperationException("The module cannot be exchanged with this deck.");
        }

        return _remaining.Dequeue();
    }

    public void ReturnToBottom(IReadOnlyList<int> modules)
    {
        foreach (int module in modules)
        {
            _remaining.Enqueue(module);
        }
    }

    public IReadOnlyList<int> Draw(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (count > _remaining.Count)
        {
            throw new InvalidOperationException("There are not enough modules in the deck.");
        }

        List<int> drawn = new(count);
        for (int index = 0; index < count; index++)
        {
            drawn.Add(_remaining.Dequeue());
        }

        return drawn.AsReadOnly();
    }
}
