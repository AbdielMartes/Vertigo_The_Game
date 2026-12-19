using System;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.Utilities.Audio;

internal sealed class MatchAudioCues(Action<AudioCue> play)
{
    private const int WarningSeconds = 5;
    private long _moveRevision;
    private DateTimeOffset? _armedTurn;
    private DateTimeOffset? _lastOwnTurn;
    private DateTimeOffset? _warnedTurn;

    public void Reset()
    {
        _moveRevision = 0;
        _armedTurn = null;
        _lastOwnTurn = null;
        _warnedTurn = null;
    }

    public void ConfirmMove(long revision, MatchBoardActionKind kind)
    {
        AudioCue? cue = kind switch
        {
            MatchBoardActionKind.Placement => AudioCue.Place,
            MatchBoardActionKind.Dismantle => AudioCue.Dismantle,
            MatchBoardActionKind.Recycled => AudioCue.Recycle,
            MatchBoardActionKind.StructuralInversion => AudioCue.Inversion,
            MatchBoardActionKind.MasterPlan => AudioCue.MasterPlan,
            _ => null
        };
        if (cue is AudioCue sound && revision > _moveRevision)
        {
            _moveRevision = revision;
            play(sound);
        }
    }

    public void ObserveTurn(DateTimeOffset? ownDeadline, bool live)
    {
        _armedTurn = live ? ownDeadline : null;
        if (!live && ownDeadline.HasValue)
        {
            _warnedTurn = ownDeadline;
        }

        if (_armedTurn is { } deadline && deadline != _lastOwnTurn)
        {
            play(AudioCue.OwnTurn);
        }

        _lastOwnTurn = ownDeadline;
    }

    public void ObserveSeconds(int? seconds)
    {
        if (seconds is > 0 and <= WarningSeconds && _armedTurn is { } deadline && deadline != _warnedTurn)
        {
            _warnedTurn = deadline;
            play(AudioCue.Time);
        }
    }

    public void Finish(bool won)
    {
        _armedTurn = null;
        play(won ? AudioCue.Victory : AudioCue.Finished);
    }
}
