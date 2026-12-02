using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchDeckTests
{
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Draw_SeededOpeningHands_ExcludeOpeningModule(int players)
    {
        for (int seed = 1; seed <= 32; seed++)
        {
            MatchRandom random = new(new Guid(seed, 0, 0, new byte[8]));
            MatchDeck deck = random.CreateDeck();

            IReadOnlyList<int> dealt = deck.Draw(players * MatchDeck.InitialHandSize);

            Assert.DoesNotContain(MatchBoardLimits.OpeningModule, dealt);
            Assert.Equal(dealt.Count, dealt.Distinct().Count());
        }
    }

    [Fact]
    public void Draw_AllModules_ContainsEachNumberExactlyOnce()
    {
        MatchDeck deck = new();

        IReadOnlyList<int> cards = deck.Draw(MatchDeck.ModuleCount);

        Assert.Equal(MatchDeck.ModuleCount, cards.Count);
        Assert.Equal(
            Enumerable.Range(MatchBoardLimits.OpeningModule + 1, MatchDeck.ModuleCount),
            cards.OrderBy(number => number));
        Assert.Equal(0, deck.RemainingCount);
    }

    [Fact]
    public void Draw_InsufficientCards_ThrowsWithoutConsumingRemainingCards()
    {
        MatchDeck deck = new();
        deck.Draw(MatchDeck.ModuleCount - 1);

        Assert.Throws<InvalidOperationException>(() => deck.Draw(2));
        Assert.Equal(1, deck.RemainingCount);
    }
}
