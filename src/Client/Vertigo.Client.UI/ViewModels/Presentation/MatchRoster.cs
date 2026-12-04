using System;
using System.Collections.Generic;
using Avalonia.Media;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Presentation;

internal sealed class MatchRoster
{
    private readonly Dictionary<Guid, int> _seats = new();
    private readonly List<MatchBoardPlayer> _players = new();

    internal IReadOnlyList<MatchBoardPlayer> Players => _players;

    internal void Update(IEnumerable<MatchBoardPlayer> activePlayers)
    {
        foreach (MatchBoardPlayer player in activePlayers)
        {
            if (_seats.TryGetValue(player.PlayerId, out int seat))
            {
                _players[seat] = player;
            }
            else
            {
                _seats.Add(player.PlayerId, _players.Count);
                _players.Add(player);
            }
        }
    }

    internal MatchBoardPlayer? Find(Guid playerId)
    {
        return _seats.TryGetValue(playerId, out int seat) ? _players[seat] : null;
    }

    internal IBrush GetBrush(Guid playerId, int fallbackSeat)
    {
        return MatchPlayerPalette.At(_seats.GetValueOrDefault(playerId, fallbackSeat));
    }

    internal void Clear()
    {
        _seats.Clear();
        _players.Clear();
    }
}
