using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Lobbies;

public sealed class LobbyPreparationRevisionTests
{
    private const string Room = "ABCDEF";
    private const string OtherRoom = "GHIJKL";

    [Fact]
    public void TryAdvance_FirstUpdate_AcceptsRevision()
    {
        LobbyPreparationRevision tracker = new();

        bool accepted = tracker.TryAdvance(Update(Room, 12), Room);

        Assert.True(accepted);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    public void TryAdvance_OlderOrDuplicateUpdate_RejectsRevision(int revision)
    {
        LobbyPreparationRevision tracker = new();
        tracker.TryAdvance(Update(Room, 12), Room);

        bool accepted = tracker.TryAdvance(Update(Room, revision), Room);

        Assert.False(accepted);
    }

    [Fact]
    public void TryAdvance_AfterLeavingRoom_DiscardsQueuedUpdate()
    {
        LobbyPreparationRevision tracker = LeaveRoom();

        bool accepted = tracker.TryAdvance(Update(Room, 5), string.Empty);

        Assert.False(accepted);
    }

    [Fact]
    public void TryAdvance_AfterLeavingRoom_AcceptsFirstRevisionOfNewRoom()
    {
        LobbyPreparationRevision tracker = LeaveRoom();
        tracker.TryAdvance(Update(Room, 5), string.Empty);

        bool accepted = tracker.TryAdvance(Update(OtherRoom, 1), OtherRoom);

        Assert.True(accepted);
    }

    [Fact]
    public void TryAdvance_AnotherRoom_RejectsUpdate()
    {
        LobbyPreparationRevision tracker = new();

        bool accepted = tracker.TryAdvance(Update(Room, 50), OtherRoom);

        Assert.False(accepted);
    }

    [Fact]
    public void TryAdvance_AfterAnotherRoomsUpdate_AcceptsCurrentRoomsRevision()
    {
        LobbyPreparationRevision tracker = new();
        tracker.TryAdvance(Update(Room, 50), OtherRoom);

        bool accepted = tracker.TryAdvance(Update(OtherRoom, 1), OtherRoom);

        Assert.True(accepted);
    }

    private static LobbyPreparationRevision LeaveRoom()
    {
        LobbyPreparationRevision tracker = new();
        tracker.TryAdvance(Update(Room, 4), Room);
        tracker.Reset();
        return tracker;
    }

    private static LobbyPreparation Update(string room, long revision)
    {
        return new LobbyPreparation { LobbyCode = room, Revision = revision };
    }
}
