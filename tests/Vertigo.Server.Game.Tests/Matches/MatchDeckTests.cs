using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchDeckTests
{
    private const int OpeningSeedCount = 32;

    public static TheoryData<int, int> OpeningDeals
    {
        get
        {
            TheoryData<int, int> cases = new();
            foreach (int players in new[] { 2, 3, 4, 5, 6 })
            {
                for (int seed = 1; seed <= OpeningSeedCount; seed++)
                {
                    cases.Add(players, seed);
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(OpeningDeals))]
    public void Draw_SeededOpeningHand_ExcludesOpeningModule(int players, int seed)
    {
        MatchDeck deck = CreateSeededDeck(seed);

        IReadOnlyList<int> dealt = deck.Draw(players * MatchDeck.InitialHandSize);

        Assert.DoesNotContain(MatchBoardLimits.OpeningModule, dealt);
    }

    [Theory]
    [MemberData(nameof(OpeningDeals))]
    public void Draw_SeededOpeningHand_HasNoDuplicateModules(int players, int seed)
    {
        MatchDeck deck = CreateSeededDeck(seed);

        IReadOnlyList<int> dealt = deck.Draw(players * MatchDeck.InitialHandSize);

        Assert.Equal(dealt.Count, dealt.Distinct().Count());
    }

    [Fact]
    public void Draw_AllModules_ContainsExactlyThePlayableRange()
    {
        MatchDeck deck = new();

        IReadOnlyList<int> cards = deck.Draw(MatchDeck.ModuleCount);

        Assert.Equal(
            Enumerable.Range(MatchBoardLimits.OpeningModule + 1, MatchDeck.ModuleCount),
            cards.OrderBy(number => number));
    }

    [Fact]
    public void Draw_AllModules_ReturnsTheRequestedNumberOfCards()
    {
        MatchDeck deck = new();

        IReadOnlyList<int> cards = deck.Draw(MatchDeck.ModuleCount);

        Assert.Equal(MatchDeck.ModuleCount, cards.Count);
    }

    [Fact]
    public void Draw_AllModules_EmptiesTheDeck()
    {
        MatchDeck deck = new();

        deck.Draw(MatchDeck.ModuleCount);

        Assert.Equal(0, deck.RemainingCount);
    }

    [Fact]
    public void Draw_InsufficientCards_ThrowsInvalidOperation()
    {
        MatchDeck deck = CreateDeckWithOneRemainingCard();

        Assert.Throws<InvalidOperationException>(() => deck.Draw(2));
    }

    [Fact]
    public void Draw_InsufficientCards_PreservesTheRemainingCard()
    {
        MatchDeck deck = CreateDeckWithOneRemainingCard();

        Record.Exception(() => deck.Draw(2));

        Assert.Equal(1, deck.RemainingCount);
    }

    private static MatchDeck CreateSeededDeck(int seed)
    {
        MatchRandom random = new(new Guid(seed, 0, 0, new byte[8]));
        return random.CreateDeck();
    }

    private static MatchDeck CreateDeckWithOneRemainingCard()
    {
        MatchDeck deck = new();
        deck.Draw(MatchDeck.ModuleCount - 1);
        return deck;
    }
}
