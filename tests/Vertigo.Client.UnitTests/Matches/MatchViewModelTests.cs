using System.Globalization;
using System.Runtime.Serialization;
using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchViewModelTests
{
    [Theory]
    [InlineData("es-MX")]
    [InlineData("en-US")]
    public void ObserveLocalConnectivity_RecoveryChanges_RejectsObserveLocalConnectivity(
        string cultureName)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());
            model.ApplyBoardFailure(
                new EndpointNotFoundException("Laboratory server unavailable."),
                1,
                isBoardRead: true);

            Assert.False(model.ObserveLocalConnectivity(true));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es-MX", "Has perdido la conexión.")]
    [InlineData("en-US", "You have lost your connection.")]
    public void ObserveLocalConnectivity_RecoveryChanges_MatchesConnectionTitle(
        string cultureName, string title)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());
            model.ApplyBoardFailure(
                new EndpointNotFoundException("Laboratory server unavailable."),
                1,
                isBoardRead: true);

            _ = model.ObserveLocalConnectivity(true);

            Assert.Equal(title, model.ConnectionTitle);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es-MX", "Reintentar ahora")]
    [InlineData("en-US", "Retry now")]
    public void ObserveLocalConnectivity_RecoveryChanges_MatchesReconnectText(
        string cultureName, string retryText)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());
            model.ApplyBoardFailure(
                new EndpointNotFoundException("Laboratory server unavailable."),
                1,
                isBoardRead: true);

            _ = model.ObserveLocalConnectivity(true);

            Assert.Equal(retryText, model.ReconnectText);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es-MX")]
    [InlineData("en-US")]
    public void ObserveLocalConnectivity_RecoveryChanges_ConfirmsObserveLocalConnectivity(
        string cultureName)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());
            model.ApplyBoardFailure(
                new EndpointNotFoundException("Laboratory server unavailable."),
                1,
                isBoardRead: true);

            _ = model.ObserveLocalConnectivity(true);

            Assert.True(model.ObserveLocalConnectivity(false));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es-MX")]
    [InlineData("en-US")]
    public void ObserveLocalConnectivity_RecoveryChanges_RejectsModelObserveLocalConnectivity(
        string cultureName)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());
            model.ApplyBoardFailure(
                new EndpointNotFoundException("Laboratory server unavailable."),
                1,
                isBoardRead: true);

            _ = model.ObserveLocalConnectivity(true);
            _ = model.ObserveLocalConnectivity(false);

            Assert.False(model.ObserveLocalConnectivity(false));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es-MX")]
    [InlineData("en-US")]
    public void ObserveLocalConnectivity_RecoveryChanges_ConfirmsNeedsReconnect(
        string cultureName)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());
            model.ApplyBoardFailure(
                new EndpointNotFoundException("Laboratory server unavailable."),
                1,
                isBoardRead: true);

            _ = model.ObserveLocalConnectivity(true);
            _ = model.ObserveLocalConnectivity(false);
            _ = model.ObserveLocalConnectivity(false);

            Assert.True(model.NeedsReconnect);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void ObserveLocalConnectivity_AuthoritativeSuspension_MatchesConnectionTitle()
    {
        MatchViewModel model = CreateModel();
        model.ApplyBoardFailure(new EndpointNotFoundException("Laboratory server unavailable."), 1, isBoardRead: true);
        model.ObserveLocalConnectivity(true);

        model.ObserveInfrastructureTransition(new MatchBoardChanged
        {
            LobbyCode = "ABC234",
            PlayerUsername = string.Empty,
            Revision = 2,
            ActionKind = MatchBoardActionKind.IsInfrastructureSuspended
        });

        Assert.Equal("Match.Connection.Infrastructure.Title", model.ConnectionTitle);
    }

    [Fact]
    public void ObserveLocalConnectivity_AuthoritativeSuspension_RejectsObserveLocalConnectivity()
    {
        MatchViewModel model = CreateModel();
        model.ApplyBoardFailure(new EndpointNotFoundException("Laboratory server unavailable."), 1, isBoardRead: true);
        model.ObserveLocalConnectivity(true);

        model.ObserveInfrastructureTransition(new MatchBoardChanged
        {
            LobbyCode = "ABC234",
            PlayerUsername = string.Empty,
            Revision = 2,
            ActionKind = MatchBoardActionKind.IsInfrastructureSuspended
        });

        Assert.False(model.ObserveLocalConnectivity(false));
    }

    [Fact]
    public void ObserveLocalConnectivity_AuthoritativeSuspension_ConfirmsNeedsReconnect()
    {
        MatchViewModel model = CreateModel();
        model.ApplyBoardFailure(new EndpointNotFoundException("Laboratory server unavailable."), 1, isBoardRead: true);
        model.ObserveLocalConnectivity(true);

        model.ObserveInfrastructureTransition(new MatchBoardChanged
        {
            LobbyCode = "ABC234",
            PlayerUsername = string.Empty,
            Revision = 2,
            ActionKind = MatchBoardActionKind.IsInfrastructureSuspended
        });
        _ = model.ObserveLocalConnectivity(false);

        Assert.True(model.NeedsReconnect);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardFailure_DependencyUnavailable_ConfirmsNeedsReconnect(bool readingBoard)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-MX");
            MatchViewModel model = new(new TextLocalizer());
            FaultException<ServiceFault> fault = new(new ServiceFault
            {
                ErrorCode = ServiceErrorCodes.DependencyUnavailable,
                MessageKey = ServiceMessageKeys.DependencyUnavailable
            });

            model.ApplyBoardFailure(fault, 1, readingBoard);

            Assert.True(model.NeedsReconnect);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardFailure_DependencyUnavailable_MatchesConnectionTitle(bool readingBoard)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-MX");
            MatchViewModel model = new(new TextLocalizer());
            FaultException<ServiceFault> fault = new(new ServiceFault
            {
                ErrorCode = ServiceErrorCodes.DependencyUnavailable,
                MessageKey = ServiceMessageKeys.DependencyUnavailable
            });

            model.ApplyBoardFailure(fault, 1, readingBoard);

            Assert.Equal("Conexión interrumpida", model.ConnectionTitle);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardFailure_DependencyUnavailable_ConfirmsModelNeedsReconnect(bool readingBoard)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-MX");
            MatchViewModel model = new(new TextLocalizer());
            FaultException<ServiceFault> fault = new(new ServiceFault
            {
                ErrorCode = ServiceErrorCodes.DependencyUnavailable,
                MessageKey = ServiceMessageKeys.DependencyUnavailable
            });

            model.ApplyBoardFailure(fault, 1, readingBoard);

            model.ObserveInfrastructureTransition(new MatchBoardChanged
            {
                LobbyCode = "ABC234",
                PlayerUsername = string.Empty,
                Revision = 2,
                ActionKind = MatchBoardActionKind.IsInfrastructureSuspended
            });

            Assert.True(model.NeedsReconnect);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardFailure_DependencyUnavailable_MatchesModelConnectionTitle(bool readingBoard)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-MX");
            MatchViewModel model = new(new TextLocalizer());
            FaultException<ServiceFault> fault = new(new ServiceFault
            {
                ErrorCode = ServiceErrorCodes.DependencyUnavailable,
                MessageKey = ServiceMessageKeys.DependencyUnavailable
            });

            model.ApplyBoardFailure(fault, 1, readingBoard);

            model.ObserveInfrastructureTransition(new MatchBoardChanged
            {
                LobbyCode = "ABC234",
                PlayerUsername = string.Empty,
                Revision = 2,
                ActionKind = MatchBoardActionKind.IsInfrastructureSuspended
            });

            Assert.Equal("Partida temporalmente suspendida", model.ConnectionTitle);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardFailure_DependencyUnavailable_MatchesConnectionStatus(bool readingBoard)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-MX");
            MatchViewModel model = new(new TextLocalizer());
            FaultException<ServiceFault> fault = new(new ServiceFault
            {
                ErrorCode = ServiceErrorCodes.DependencyUnavailable,
                MessageKey = ServiceMessageKeys.DependencyUnavailable
            });

            model.ApplyBoardFailure(fault, 1, readingBoard);

            model.ObserveInfrastructureTransition(new MatchBoardChanged
            {
                LobbyCode = "ABC234",
                PlayerUsername = string.Empty,
                Revision = 2,
                ActionKind = MatchBoardActionKind.IsInfrastructureSuspended
            });

            Assert.Equal("Esperando que vuelva el servicio…", model.ConnectionStatus);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void ApplyBoardFailure_ActionTimeout_StartsReadRecovery()
    {
        MatchViewModel model = CreateModel();

        model.ApplyBoardFailure(new TimeoutException(), 1, isBoardRead: false);

        Assert.True(model.NeedsReconnect);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void IsRetryableBoardFailure_Timeout_RequiresReadWithNewerNotification(
        bool isBoardRead, bool newerNotification, bool retryable)
    {
        Assert.Equal(retryable,
            MatchViewModel.IsRetryableBoardFailure(new TimeoutException(), isBoardRead, newerNotification));
    }

    [Theory]
    [InlineData(ServiceErrorCodes.Unexpected, true, true)]
    [InlineData(ServiceErrorCodes.Unexpected, false, false)]
    [InlineData(ServiceErrorCodes.Unauthorized, true, false)]
    public void IsRetryableBoardFailure_ServiceFault_RetriesOnlyUnexpectedReadFault(
        string errorCode, bool isBoardRead, bool retryable)
    {
        FaultException<ServiceFault> fault = new(new ServiceFault { ErrorCode = errorCode });
        Assert.Equal(retryable, MatchViewModel.IsRetryableBoardFailure(fault, isBoardRead, false));
    }

    [Theory]
    [InlineData("es-MX", "Plano Maestro")]
    [InlineData("en-US", "Master Plan")]
    public void MasterPlanTitle_ConfiguredCulture_UsesLocalizedResources(string cultureName, string expected)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());

            Assert.Equal(expected, model.MasterPlanTitle);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void RefreshLocalization_MatchPanel_IncludesChatText()
    {
        MatchViewModel model = CreateModel();
        List<string?> changes = [];
        model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        model.RefreshLocalization();

        Assert.Contains(nameof(MatchViewModel.ChatText), changes);
    }

    [Fact]
    public void RefreshLocalization_MatchPanel_IncludesRecentMovesText()
    {
        MatchViewModel model = CreateModel();
        List<string?> changes = [];
        model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        model.RefreshLocalization();

        _ = nameof(MatchViewModel.ChatText);

        Assert.Contains(nameof(MatchViewModel.RecentMovesText), changes);
    }

    [Fact]
    public void RefreshLocalization_MatchPanel_IncludesMasterPlanTitle()
    {
        MatchViewModel model = CreateModel();
        List<string?> changes = [];
        model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        model.RefreshLocalization();

        _ = nameof(MatchViewModel.ChatText);
        _ = nameof(MatchViewModel.RecentMovesText);

        Assert.Contains(nameof(MatchViewModel.MasterPlanTitle), changes);
    }

    [Fact]
    public void Activate_ValidMatch_ConfirmsActivated()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();

        bool activated = model.Activate(matchId, "ABC234");

        Assert.True(activated);
    }

    [Fact]
    public void Activate_ValidMatch_MatchesMatchId()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();

        bool activated = model.Activate(matchId, "ABC234");

        Assert.Equal(matchId, model.MatchId);
    }

    [Fact]
    public void Activate_ValidMatch_MatchesLobbyCode()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();

        bool activated = model.Activate(matchId, "ABC234");

        Assert.Equal("ABC234", model.LobbyCode);
    }

    [Fact]
    public void Activate_SameMatch_RejectsActivated()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.DraftMessage = "Mensaje sin enviar";

        bool activated = model.Activate(matchId, "abc234");

        Assert.False(activated);
    }

    [Fact]
    public void Activate_SameMatch_MatchesDraftMessage()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.DraftMessage = "Mensaje sin enviar";

        bool activated = model.Activate(matchId, "abc234");

        Assert.Equal("Mensaje sin enviar", model.DraftMessage);
    }

    [Fact]
    public void ApplyChatMessage_OutsideCurrentMatch_HasOneChatMessages()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", Text = "Solo sala" });
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), Text = "Otra partida"
        });
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "XYZ789", MatchId = matchId });
        DateTime sentAt = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "abc234", MatchId = matchId, Text = "¡Vamos!", SenderUsername = "Ana", SentAt = sentAt
        });

        MatchChatRow message = Assert.Single(model.ChatMessages);
    }

    [Fact]
    public void ApplyChatMessage_OutsideCurrentMatch_MatchesText()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", Text = "Solo sala" });
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), Text = "Otra partida"
        });
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "XYZ789", MatchId = matchId });
        DateTime sentAt = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "abc234", MatchId = matchId, Text = "¡Vamos!", SenderUsername = "Ana", SentAt = sentAt
        });

        MatchChatRow message = model.ChatMessages.First();

        Assert.Equal("¡Vamos!", message.Text);
    }

    [Fact]
    public void ApplyChatMessage_OutsideCurrentMatch_MatchesSender()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", Text = "Solo sala" });
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), Text = "Otra partida"
        });
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "XYZ789", MatchId = matchId });
        DateTime sentAt = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "abc234", MatchId = matchId, Text = "¡Vamos!", SenderUsername = "Ana", SentAt = sentAt
        });

        MatchChatRow message = model.ChatMessages.First();

        Assert.Equal("Ana", message.Sender);
    }

    [Fact]
    public void ApplyChatMessage_OutsideCurrentMatch_MatchesSentAt()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", Text = "Solo sala" });
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), Text = "Otra partida"
        });
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "XYZ789", MatchId = matchId });
        DateTime sentAt = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "abc234", MatchId = matchId, Text = "¡Vamos!", SenderUsername = "Ana", SentAt = sentAt
        });

        MatchChatRow message = model.ChatMessages.First();

        Assert.Equal(sentAt, message.SentAt);
    }

    [Fact]
    public void ApplyChatMessage_OutsideCurrentMatch_MatchesKind()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", Text = "Solo sala" });
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), Text = "Otra partida"
        });
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "XYZ789", MatchId = matchId });
        DateTime sentAt = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "abc234", MatchId = matchId, Text = "¡Vamos!", SenderUsername = "Ana", SentAt = sentAt
        });

        MatchChatRow message = model.ChatMessages.First();

        Assert.Equal(DateTimeKind.Utc, message.SentAt.Kind);
    }

    [Fact]
    public void ApplyChatMessage_OutsideCurrentMatch_MatchesLocalTimeText()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", Text = "Solo sala" });
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), Text = "Otra partida"
        });
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "XYZ789", MatchId = matchId });
        DateTime sentAt = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "abc234", MatchId = matchId, Text = "¡Vamos!", SenderUsername = "Ana", SentAt = sentAt
        });

        MatchChatRow message = model.ChatMessages.First();

        Assert.Equal(sentAt.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture), message.LocalTimeText);
    }

    [Theory]
    [InlineData(-360, "17:07")]
    [InlineData(120, "01:07")]
    [InlineData(330, "04:37")]
    public void FormatTime_ServerTimestamp_MatchesFormatTime(int offsetMinutes, string expected)
    {
        const string ZoneName = "Test zone";
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone(
            ZoneName,
            TimeSpan.FromMinutes(offsetMinutes),
            ZoneName,
            ZoneName);
        DateTime utc = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);

        Assert.Equal(expected, MatchChatRow.FormatTime(utc, zone));
    }

    [Theory]
    [InlineData(-360, "17:07")]
    [InlineData(120, "01:07")]
    [InlineData(330, "04:37")]
    public void FormatTime_ServerTimestamp_MatchesSpecifyKindFormatTime(int offsetMinutes, string expected)
    {
        const string ZoneName = "Test zone";
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone(
            ZoneName,
            TimeSpan.FromMinutes(offsetMinutes),
            ZoneName,
            ZoneName);
        DateTime utc = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);

        _ = MatchChatRow.FormatTime(utc, zone);

        Assert.Equal(expected, MatchChatRow.FormatTime(DateTime.SpecifyKind(utc, DateTimeKind.Unspecified), zone));
    }

    [Fact]
    public void LocalTimeText_MissingTimestamp_IsEmpty()
    {
        MatchChatRow message = new() { Sender = "Ana", Text = "¡Vamos!" };

        Assert.Empty(message.LocalTimeText);
    }

    [Fact]
    public void ApplyChatNotification_QueuedBeforeAccountChange_LeavesEmptyChatMessages()
    {
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(Sessions.PlayerSessionTests.CreateSession("old"));
        long original = TestValue.Require(session.Generation);
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        LobbyChatMessage message = new() { LobbyCode = "ABC234", MatchId = matchId, Text = "fixture" };
        Action applyQueued = () => model.ApplyChatNotification(original, message);

        session.SetSession(Sessions.PlayerSessionTests.CreateSession("new"));
        applyQueued();

        Assert.Empty(model.ChatMessages);
    }

    [Fact]
    public void ApplyChatNotification_QueuedBeforeAccountChange_HasOneChatMessages()
    {
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(Sessions.PlayerSessionTests.CreateSession("old"));
        long original = TestValue.Require(session.Generation);
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        LobbyChatMessage message = new() { LobbyCode = "ABC234", MatchId = matchId, Text = "fixture" };
        Action applyQueued = () => model.ApplyChatNotification(original, message);

        session.SetSession(Sessions.PlayerSessionTests.CreateSession("new"));
        applyQueued();
        model.ApplyChatNotification(session.Generation, message);

        Assert.Single(model.ChatMessages);
    }

    [Fact]
    public void ApplyChatMessage_HistoryAtCapacity_MatchesChatMessages()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");

        for (int index = 0; index <= 100; index++)
        {
            model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", MatchId = matchId,
                Text = $"#{index}" });
        }

        Assert.Equal(100, model.ChatMessages.Count);
    }

    [Fact]
    public void ApplyChatMessage_HistoryAtCapacity_MatchesText()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");

        for (int index = 0; index <= 100; index++)
        {
            model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", MatchId = matchId,
                Text = $"#{index}" });
        }

        Assert.Equal("#1", model.ChatMessages[0].Text);
    }

    [Fact]
    public void ApplyChatMessage_HistoryAtCapacity_MatchesChatMessagesText()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");

        for (int index = 0; index <= 100; index++)
        {
            model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", MatchId = matchId,
                Text = $"#{index}" });
        }

        Assert.Equal("#100", model.ChatMessages[^1].Text);
    }

    [Fact]
    public void Activate_AnotherMatch_ClearsChatHistory()
    {
        MatchViewModel model = CreateModel();
        Guid firstMatch = Guid.NewGuid();
        model.Activate(firstMatch, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", MatchId = firstMatch, Text = "Hola" });
        model.Activate(Guid.NewGuid(), "ABC234");

        Assert.Empty(model.ChatMessages);
    }

    [Fact]
    public void Activate_EmptyMatchId_RejectsActivated()
    {
        MatchViewModel model = CreateModel();

        bool activated = model.Activate(Guid.Empty, "ABC234");

        Assert.False(activated);
    }

    [Fact]
    public void Activate_EmptyMatchId_MatchesMatchIdEmpty()
    {
        MatchViewModel model = CreateModel();

        bool activated = model.Activate(Guid.Empty, "ABC234");

        Assert.Equal(Guid.Empty, model.MatchId);
    }

    [Fact]
    public void Reset_ActiveMatch_MatchesMatchIdEmpty()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = "Hola";

        model.Reset();

        Assert.Equal(Guid.Empty, model.MatchId);
    }

    [Fact]
    public void Reset_ActiveMatch_LeavesLobbyCodeEmpty()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = "Hola";

        model.Reset();

        Assert.Empty(model.LobbyCode);
    }

    [Fact]
    public void Reset_ActiveMatch_LeavesDraftMessageEmpty()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = "Hola";

        model.Reset();

        Assert.Empty(model.DraftMessage);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_PlayerSelection_ConfirmsApplyBoard(bool targetStillPresent)
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchBoardPlayer otherPlayer = new() { PlayerId = Guid.NewGuid(), Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 1,
            Players = [new MatchBoardPlayer { PlayerId = targetId, Username = "Luis" }, otherPlayer]
        });
        model.SelectedPlayer = model.Players[0];

        MatchObservation updated = new()
        {
            MatchId = matchId,
            Revision = 2,
            Players = [otherPlayer]
        };
        if (targetStillPresent)
        {
            updated.Players.Add(new MatchBoardPlayer { PlayerId = targetId, Username = "Luis", FloorsBuilt = 2 });
        }

        Assert.True(model.ApplyBoard(updated));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_PlayerSelection_ReusesSelectedPlayer(bool targetStillPresent)
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchBoardPlayer otherPlayer = new() { PlayerId = Guid.NewGuid(), Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 1,
            Players = [new MatchBoardPlayer { PlayerId = targetId, Username = "Luis" }, otherPlayer]
        });
        model.SelectedPlayer = model.Players[0];

        MatchObservation updated = new()
        {
            MatchId = matchId,
            Revision = 2,
            Players = [otherPlayer]
        };
        if (targetStillPresent)
        {
            updated.Players.Add(new MatchBoardPlayer { PlayerId = targetId, Username = "Luis", FloorsBuilt = 2 });
        }

        _ = model.ApplyBoard(updated);

        Assert.Same(targetStillPresent ? model.Players[1] : null, model.SelectedPlayer);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_PlayerSelection_MatchesSelectedPlayer(bool targetStillPresent)
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchBoardPlayer otherPlayer = new() { PlayerId = Guid.NewGuid(), Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 1,
            Players = [new MatchBoardPlayer { PlayerId = targetId, Username = "Luis" }, otherPlayer]
        });
        model.SelectedPlayer = model.Players[0];

        MatchObservation updated = new()
        {
            MatchId = matchId,
            Revision = 2,
            Players = [otherPlayer]
        };
        if (targetStillPresent)
        {
            updated.Players.Add(new MatchBoardPlayer { PlayerId = targetId, Username = "Luis", FloorsBuilt = 2 });
        }

        _ = model.ApplyBoard(updated);

        Assert.Equal(targetStillPresent ? 2 : (int?)null, model.SelectedPlayer?.FloorsBuilt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_PlayerSelection_LeavesUnsetSelectedPlayer(bool targetStillPresent)
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchBoardPlayer otherPlayer = new() { PlayerId = Guid.NewGuid(), Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 1,
            Players = [new MatchBoardPlayer { PlayerId = targetId, Username = "Luis" }, otherPlayer]
        });
        model.SelectedPlayer = model.Players[0];

        MatchObservation updated = new()
        {
            MatchId = matchId,
            Revision = 2,
            Players = [otherPlayer]
        };
        if (targetStillPresent)
        {
            updated.Players.Add(new MatchBoardPlayer { PlayerId = targetId, Username = "Luis", FloorsBuilt = 2 });
        }

        _ = model.ApplyBoard(updated);

        model.Activate(Guid.NewGuid(), "DEF234");

        Assert.Null(model.SelectedPlayer);
    }

    [Fact]
    public void ApplyBoard_ClosedRound_ConfirmsAccepted()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchRoundSummary summary = new() { RoundNumber = 1 };

        bool accepted = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 20,
            RoundNumber = 2,
            RoundSummaries = new List<MatchRoundSummary> { summary }
        });
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 19, RoundNumber = 1 });

        Assert.True(accepted);
    }

    [Fact]
    public void ApplyBoard_ClosedRound_RejectsStale()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchRoundSummary summary = new() { RoundNumber = 1 };

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 20,
            RoundNumber = 2,
            RoundSummaries = new List<MatchRoundSummary> { summary }
        });
        bool stale = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 19, RoundNumber = 1 });

        Assert.False(stale);
    }

    [Fact]
    public void ApplyBoard_ClosedRound_MatchesRoundNumber()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchRoundSummary summary = new() { RoundNumber = 1 };

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 20,
            RoundNumber = 2,
            RoundSummaries = new List<MatchRoundSummary> { summary }
        });
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 19, RoundNumber = 1 });

        Assert.Equal(1, model.RoundSummaries[0].RoundNumber);
    }

    [Fact]
    public void ApplyBoard_ClosedRound_HasOneRoundSummaries()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchRoundSummary summary = new() { RoundNumber = 1 };

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 20,
            RoundNumber = 2,
            RoundSummaries = new List<MatchRoundSummary> { summary }
        });
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 19, RoundNumber = 1 });

        Assert.Single(model.RoundSummaries);
    }

    [Fact]
    public void ApplyBoard_ClosedRound_LeavesEmptyRoundSummaries()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchRoundSummary summary = new() { RoundNumber = 1 };

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 20,
            RoundNumber = 2,
            RoundSummaries = new List<MatchRoundSummary> { summary }
        });
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 19, RoundNumber = 1 });
        model.Reset();

        Assert.Empty(model.RoundSummaries);
    }

    [Fact]
    public void GetMatchUpdate_SerializedResponse_ReturnsReadObject()
    {
        DataContractSerializer serializer = new(typeof(MatchSyncUpdate));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, new MatchSyncUpdate
        {
            Rounds = [],
            Presence = new MatchPresence()
        });
        stream.Position = 0;

        MatchSyncUpdate update = Assert.IsType<MatchSyncUpdate>(serializer.ReadObject(stream));
    }

    [Fact]
    public void GetMatchUpdate_SerializedResponse_LeavesEmptyRequire()
    {
        DataContractSerializer serializer = new(typeof(MatchSyncUpdate));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, new MatchSyncUpdate
        {
            Rounds = [],
            Presence = new MatchPresence()
        });
        stream.Position = 0;

        MatchSyncUpdate update = ((MatchSyncUpdate)serializer.ReadObject(stream)!);

        Assert.Empty(TestValue.Require(update.Rounds));
    }

    [Fact]
    public void GetMatchUpdate_SerializedResponse_LeavesUnsetRecentMoves()
    {
        DataContractSerializer serializer = new(typeof(MatchSyncUpdate));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, new MatchSyncUpdate
        {
            Rounds = [],
            Presence = new MatchPresence()
        });
        stream.Position = 0;

        MatchSyncUpdate update = ((MatchSyncUpdate)serializer.ReadObject(stream)!);

        Assert.Null(update.RecentMoves);
    }

    [Fact]
    public void GetMatchUpdate_SerializedResponse_LeavesEmptyExpelled()
    {
        DataContractSerializer serializer = new(typeof(MatchSyncUpdate));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, new MatchSyncUpdate
        {
            Rounds = [],
            Presence = new MatchPresence()
        });
        stream.Position = 0;

        MatchSyncUpdate update = ((MatchSyncUpdate)serializer.ReadObject(stream)!);

        Assert.Empty(TestValue.Require(update.Presence).Expelled);
    }

    [Fact]
    public void GetMatchUpdate_SerializedResponse_LeavesEmptyExpelledByVote()
    {
        DataContractSerializer serializer = new(typeof(MatchSyncUpdate));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, new MatchSyncUpdate
        {
            Rounds = [],
            Presence = new MatchPresence()
        });
        stream.Position = 0;

        MatchSyncUpdate update = ((MatchSyncUpdate)serializer.ReadObject(stream)!);

        Assert.Empty(TestValue.Require(update.Presence).ExpelledByVote);
    }

    [Fact]
    public void GetMatchUpdate_SerializedResponse_LeavesUnsetVoting()
    {
        DataContractSerializer serializer = new(typeof(MatchSyncUpdate));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, new MatchSyncUpdate
        {
            Rounds = [],
            Presence = new MatchPresence()
        });
        stream.Position = 0;

        MatchSyncUpdate update = ((MatchSyncUpdate)serializer.ReadObject(stream)!);

        Assert.Null(update.Voting);
    }

    [Fact]
    public void ApplyBoard_WithRecentMoves_ConfirmsApplyBoard()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId,
            Revision = 5,
            RecentMoves =
            {
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 1, PreviousTop = 12, CardNumbers = { 15 } },
                new MatchBoardMove { PlayerUsername = "Beto", PilePosition = 2,
                    ActionKind = MatchBoardActionKind.Dismantle },
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 3, PreviousTop = 20,
                    ActionKind = MatchBoardActionKind.MasterPlan, CardNumbers = { 24, 30 } }
            }
        };

        Assert.True(model.ApplyBoard(board));
    }

    [Fact]
    public void ApplyBoard_WithRecentMoves_RejectsApplyBoard()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId,
            Revision = 5,
            RecentMoves =
            {
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 1, PreviousTop = 12, CardNumbers = { 15 } },
                new MatchBoardMove { PlayerUsername = "Beto", PilePosition = 2,
                    ActionKind = MatchBoardActionKind.Dismantle },
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 3, PreviousTop = 20,
                    ActionKind = MatchBoardActionKind.MasterPlan, CardNumbers = { 24, 30 } }
            }
        };

        _ = model.ApplyBoard(board);

        Assert.False(model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 }));
    }

    [Fact]
    public void ApplyBoard_WithRecentMoves_MatchesRecentMoves()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId,
            Revision = 5,
            RecentMoves =
            {
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 1, PreviousTop = 12, CardNumbers = { 15 } },
                new MatchBoardMove { PlayerUsername = "Beto", PilePosition = 2,
                    ActionKind = MatchBoardActionKind.Dismantle },
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 3, PreviousTop = 20,
                    ActionKind = MatchBoardActionKind.MasterPlan, CardNumbers = { 24, 30 } }
            }
        };

        _ = model.ApplyBoard(board);
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });

        string[] expected = { "Ana jugó 12 → 15 · torre 1",
            "Beto desmontó la torre 2.", "Ana usó un Plano Maestro: 20 → 24 → 30 · torre 3" };

        Assert.Equal(expected, model.RecentMoves.Select(move => move.Text));
    }

    [Fact]
    public void ApplyBoard_WithRecentMoves_LeavesEmptyRecentMoves()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId,
            Revision = 5,
            RecentMoves =
            {
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 1, PreviousTop = 12, CardNumbers = { 15 } },
                new MatchBoardMove { PlayerUsername = "Beto", PilePosition = 2,
                    ActionKind = MatchBoardActionKind.Dismantle },
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 3, PreviousTop = 20,
                    ActionKind = MatchBoardActionKind.MasterPlan, CardNumbers = { 24, 30 } }
            }
        };

        _ = model.ApplyBoard(board);
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        model.Reset();

        Assert.Empty(model.RecentMoves);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public void ApplyBoard_DepartureAndExpulsion_ConfirmsApplied(
        string culture)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            MatchViewModel model = new(new TextLocalizer());
            Guid matchId = Guid.NewGuid();
            model.Activate(matchId, "ABC234");
            MatchObservation board = new()
            {
                MatchId = matchId,
                Revision = 2,
                RecentMoves =
                [
                    new() { Revision = 1, ActionKind = MatchBoardActionKind.LeftMatch, PlayerUsername = "Rafa" },
                    new() { Revision = 2, ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }
                ]
            };

            bool applied = model.ApplyBoard(board);

            Assert.True(applied);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es", "Rafa abandonó la partida.", "Expulsaron a Rafa por votación.")]
    [InlineData("en", "Rafa left the match.", "Rafa was expelled by vote.")]
    public void ApplyBoard_DepartureAndExpulsion_MatchesRecentMoves(
        string culture, string departure, string expulsion)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            MatchViewModel model = new(new TextLocalizer());
            Guid matchId = Guid.NewGuid();
            model.Activate(matchId, "ABC234");
            MatchObservation board = new()
            {
                MatchId = matchId,
                Revision = 2,
                RecentMoves =
                [
                    new() { Revision = 1, ActionKind = MatchBoardActionKind.LeftMatch, PlayerUsername = "Rafa" },
                    new() { Revision = 2, ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }
                ]
            };

            _ = model.ApplyBoard(board);

            Assert.Equal(new[] { departure, expulsion }, model.RecentMoves.Select(move => move.Text));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_ConfirmsApplyMove()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;

        Assert.True(ApplyMove(revision: 5, moveRevision: 5));

        bool ApplyMove(long revision, long moveRevision)
        {
            return model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            });
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_ConfirmsChanges()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;
        _ = ApplyMove(revision: 5, moveRevision: 5);

        Assert.True(changes > 0);

        bool ApplyMove(long revision, long moveRevision)
        {
            return model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            });
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_ConfirmsRevisionApplyMove()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;
        _ = ApplyMove(revision: 5, moveRevision: 5);

        changes = 0;

        Assert.True(ApplyMove(revision: 6, moveRevision: 5));

        bool ApplyMove(long revision, long moveRevision)
        {
            return model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            });
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_MatchesChanges()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;
        _ = ApplyMove(revision: 5, moveRevision: 5);

        changes = 0;
        _ = ApplyMove(revision: 6, moveRevision: 5);

        Assert.Equal(0, changes);

        bool ApplyMove(long revision, long moveRevision)
        {
            return model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            });
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_ConfirmsMoveRevisionApplyMove()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;
        _ = ApplyMove(revision: 5, moveRevision: 5);

        changes = 0;
        _ = ApplyMove(revision: 6, moveRevision: 5);

        Assert.True(ApplyMove(revision: 7, moveRevision: 7));

        bool ApplyMove(long revision, long moveRevision)
        {
            return model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            });
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_ChangesConfirmsChanges()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;
        _ = ApplyMove(revision: 5, moveRevision: 5);

        changes = 0;
        _ = ApplyMove(revision: 6, moveRevision: 5);

        _ = ApplyMove(revision: 7, moveRevision: 7);

        Assert.True(changes > 0);

        bool ApplyMove(long revision, long moveRevision)
        {
            return model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            });
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_MatchesRevision()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;
        _ = ApplyMove(revision: 5, moveRevision: 5);

        changes = 0;
        _ = ApplyMove(revision: 6, moveRevision: 5);

        _ = ApplyMove(revision: 7, moveRevision: 7);

        Assert.Equal(7, model.RecentMoves.First().Revision);

        bool ApplyMove(long revision, long moveRevision)
        {
            return model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            });
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_HasOneRecentMoves()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;
        _ = ApplyMove(revision: 5, moveRevision: 5);

        changes = 0;
        _ = ApplyMove(revision: 6, moveRevision: 5);

        _ = ApplyMove(revision: 7, moveRevision: 7);

        Assert.Single(model.RecentMoves);

        bool ApplyMove(long revision, long moveRevision)
        {
            return model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            });
        }
    }

    [Fact]
    public void ApplyBoard_FinalResult_ConfirmsApplyBoard()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation final = new()
        {
            MatchId = matchId,
            Revision = 30,
            EndReason = MatchEndReason.Completed,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } },
            RoundSummaries = { new MatchRoundSummary { RoundNumber = 3 } }
        };

        Assert.True(model.ApplyBoard(final));
    }

    [Fact]
    public void ApplyBoard_FinalResult_RejectsApplyBoard()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation final = new()
        {
            MatchId = matchId,
            Revision = 30,
            EndReason = MatchEndReason.Completed,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } },
            RoundSummaries = { new MatchRoundSummary { RoundNumber = 3 } }
        };

        _ = model.ApplyBoard(final);

        Assert.False(model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 29 }));
    }

    [Fact]
    public void ApplyBoard_FinalResult_ConfirmsHasFinalResult()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation final = new()
        {
            MatchId = matchId,
            Revision = 30,
            EndReason = MatchEndReason.Completed,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } },
            RoundSummaries = { new MatchRoundSummary { RoundNumber = 3 } }
        };

        _ = model.ApplyBoard(final);
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 29 });

        Assert.True(model.Results.HasFinalResult);
    }

    [Fact]
    public void ApplyBoard_FinalResult_ConfirmsIsExpanded()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation final = new()
        {
            MatchId = matchId,
            Revision = 30,
            EndReason = MatchEndReason.Completed,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } },
            RoundSummaries = { new MatchRoundSummary { RoundNumber = 3 } }
        };

        _ = model.ApplyBoard(final);
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 29 });

        Assert.True(model.Results.IsExpanded);
    }

    [Fact]
    public void ApplyBoard_FinalResult_RejectsHasResults()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation final = new()
        {
            MatchId = matchId,
            Revision = 30,
            EndReason = MatchEndReason.Completed,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } },
            RoundSummaries = { new MatchRoundSummary { RoundNumber = 3 } }
        };

        _ = model.ApplyBoard(final);
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 29 });

        model.Activate(Guid.NewGuid(), "XYZ789");

        Assert.False(model.Results.HasResults);
    }

    [Fact]
    public void ApplyBoard_FinalResult_RejectsIsExpanded()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation final = new()
        {
            MatchId = matchId,
            Revision = 30,
            EndReason = MatchEndReason.Completed,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } },
            RoundSummaries = { new MatchRoundSummary { RoundNumber = 3 } }
        };

        _ = model.ApplyBoard(final);
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 29 });

        model.Activate(Guid.NewGuid(), "XYZ789");

        Assert.False(model.Results.IsExpanded);
    }

    [Fact]
    public void ApplyBoard_FinalResult_LeavesEmptyRoundSummaries()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation final = new()
        {
            MatchId = matchId,
            Revision = 30,
            EndReason = MatchEndReason.Completed,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } },
            RoundSummaries = { new MatchRoundSummary { RoundNumber = 3 } }
        };

        _ = model.ApplyBoard(final);
        _ = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 29 });

        model.Activate(Guid.NewGuid(), "XYZ789");

        Assert.Empty(model.RoundSummaries);
    }

    [Fact]
    public void ApplyBoard_FinalResult_MatchesExitConfirmTitleText()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");

        Assert.Equal("Match.ExitConfirmTitle", model.ExitConfirmTitleText);
    }

    [Fact]
    public void ApplyBoard_FinalResult_ConfirmsCompletedApplyBoard()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");

        Assert.True(model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 10,
            EndReason = MatchEndReason.Completed
        }));
    }

    [Fact]
    public void ApplyBoard_FinalResult_OffersContinue()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 10,
            EndReason = MatchEndReason.Completed
        });

        Assert.Equal("Match.Results.Continue", model.ExitText);
    }

    [Fact]
    public void ApplyBoard_FinalResult_MatchesExitConfirmBodyText()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 10,
            EndReason = MatchEndReason.Completed
        });

        Assert.Equal("Match.Exit.FinalBody", model.ExitConfirmBodyText);
    }

    [Fact]
    public void ApplyBoard_OngoingMatch_MatchesExitText()
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        _ = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });

        Assert.Equal("Match.Exit", model.ExitText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_OngoingMatch_ConfirmsApplyBoard(bool localWasExpelled)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        List<string?> changed = new();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.True(model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 5,
            ExpelledPlayerIds = { localWasExpelled ? local : other }
        }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_OngoingMatch_MatchesModelExitText(bool localWasExpelled)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        List<string?> changed = new();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 5,
            ExpelledPlayerIds = { localWasExpelled ? local : other }
        });

        Assert.Equal(localWasExpelled ? "Match.Exit.ReturnHome" : "Match.Exit", model.ExitText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_OngoingMatch_MatchesExitConfirmTitleText(bool localWasExpelled)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        List<string?> changed = new();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 5,
            ExpelledPlayerIds = { localWasExpelled ? local : other }
        });

        Assert.Equal(localWasExpelled ? "Match.Exit.ReturnHome" : "Match.ExitConfirmTitle", model.ExitConfirmTitleText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_OngoingMatch_MatchesExitConfirmBodyText(bool localWasExpelled)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        List<string?> changed = new();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 5,
            ExpelledPlayerIds = { localWasExpelled ? local : other }
        });

        Assert.Equal(localWasExpelled ? "Match.Exit.FinalBody" : "Match.ExitConfirmBody", model.ExitConfirmBodyText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_OngoingMatch_IncludesExitText(bool localWasExpelled)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        List<string?> changed = new();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 5,
            ExpelledPlayerIds = { localWasExpelled ? local : other }
        });

        Assert.Contains(nameof(MatchViewModel.ExitText), changed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_OngoingMatch_IncludesNameofExitText(bool localWasExpelled)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        List<string?> changed = new();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 5,
            ExpelledPlayerIds = { localWasExpelled ? local : other }
        });
        _ = nameof(MatchViewModel.ExitText);
        changed.Clear();
        model.Activate(Guid.NewGuid(), "XYZ789");

        Assert.Contains(nameof(MatchViewModel.ExitText), changed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_OngoingMatch_ChangedMatchesExitText(bool localWasExpelled)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        List<string?> changed = new();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        _ = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 5,
            ExpelledPlayerIds = { localWasExpelled ? local : other }
        });
        _ = nameof(MatchViewModel.ExitText);
        changed.Clear();
        model.Activate(Guid.NewGuid(), "XYZ789");
        _ = nameof(MatchViewModel.ExitText);

        Assert.Equal("Match.Exit", model.ExitText);
    }

    [Fact]
    public void RequestExit_ResolvedBoardContext_RejectsCanExecute()
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        model.Activate(Guid.NewGuid(), "ABC234");

        Assert.False(model.ConfirmExitCommand.CanExecute(null));
    }

    [Fact]
    public void RequestExit_ResolvedBoardContext_ConfirmsIsExitConfirmationOpen()
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        model.Activate(Guid.NewGuid(), "ABC234");
        _ = model.ConfirmExitCommand.CanExecute(null);

        model.RequestExitCommand.Execute(null);

        Assert.True(model.IsExitConfirmationOpen);
    }

    [Fact]
    public void RequestExit_ResolvedBoardContext_ConfirmsCanExecute()
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        model.Activate(Guid.NewGuid(), "ABC234");
        _ = model.ConfirmExitCommand.CanExecute(null);

        model.RequestExitCommand.Execute(null);

        Assert.True(model.ConfirmExitCommand.CanExecute(null));
    }

    [Fact]
    public void RequestExit_ResolvedBoardContext_MatchesExitConfirmTitleText()
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        model.Activate(Guid.NewGuid(), "ABC234");
        _ = model.ConfirmExitCommand.CanExecute(null);

        model.RequestExitCommand.Execute(null);
        _ = model.ConfirmExitCommand.CanExecute(null);

        Assert.Equal("Match.ExitConfirmTitle", model.ExitConfirmTitleText);
    }

    [Theory]
    [InlineData(false, "2")]
    [InlineData(true, "1")]
    public void ApplyLoadedBoard_ChannelLostDuringRequest_DiscardsThePreviousChannelsReply(
        bool lostChannel, string expectedRound)
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchBoardContext context = provider.GetRequiredService<MatchBoardContext>();
        context.Session.SetSession(Sessions.PlayerSessionTests.CreateSession("laboratory"));
        MatchViewModel model = new(context, provider.GetRequiredService<IChatClient>());
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, RoundNumber = 1, Revision = 1 });
        MatchViewModel.BoardRequestIdentity request = new(TestValue.Require(context.Session.Generation), matchId, 1);
        MatchSyncUpdate update = new()
        {
            Cursor = new MatchSyncCursor { MatchId = matchId, Revision = 2 },
            Turn = new MatchTurn { RoundNumber = 2 }
        };
        if (lostChannel)
        {
            model.ObserveMatchChannelLoss();
        }

        model.ApplyLoadedBoard((update, TimeProvider.System.GetTimestamp()), request, (false, 0));

        Assert.Equal(expectedRound, model.RoundLabel);
    }

    [Fact]
    public void ApplyTurnFailure_ConfirmedRejection_UsesPublishedMessage()
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        FaultException<ServiceFault> rejection = new(new ServiceFault
        {
            ErrorCode = ServiceErrorCodes.MatchNotYourTurn, MessageKey = ServiceMessageKeys.MatchNotYourTurn
        });

        model.ApplyTurnFailure(rejection, 1);

        Assert.Equal(ServiceMessageKeys.MatchNotYourTurn, model.TurnError);
    }

    [Fact]
    public void ApplyTurnFailure_ConfirmedRejection_ShowsNoticeNearActions()
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        FaultException<ServiceFault> rejection = new(new ServiceFault
        {
            ErrorCode = ServiceErrorCodes.MatchNotYourTurn, MessageKey = ServiceMessageKeys.MatchNotYourTurn
        });

        model.ApplyTurnFailure(rejection, 1);

        Assert.True(model.HasTurnError);
    }

    [Fact]
    public void ApplyTurnFailure_ConfirmedRejection_LeavesGlobalNoticeHidden()
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        FaultException<ServiceFault> rejection = new(new ServiceFault
        {
            ErrorCode = ServiceErrorCodes.MatchNotYourTurn, MessageKey = ServiceMessageKeys.MatchNotYourTurn
        });

        model.ApplyTurnFailure(rejection, 1);

        Assert.False(model.HasError);
    }

    [Fact]
    public void ApplyTurnFailure_ConfirmedRejection_KeepsBoardAvailable()
    {
        using ServiceProvider provider = CreateBoardServices();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        FaultException<ServiceFault> rejection = new(new ServiceFault
        {
            ErrorCode = ServiceErrorCodes.MatchNotYourTurn, MessageKey = ServiceMessageKeys.MatchNotYourTurn
        });

        model.ApplyTurnFailure(rejection, 1);

        Assert.False(model.NeedsReconnect);
    }

    [Fact]
    public void ApplyTurnFailure_LostResponse_ShowsUnconfirmedOutcome()
    {
        MatchViewModel model = CreateModel();

        model.ApplyTurnFailure(new TimeoutException(), 1);

        Assert.Equal("Match.Action.OutcomeUnknown", model.ConnectionText);
    }

    [Fact]
    public void ApplyTurnFailure_LostResponse_StartsRecovery()
    {
        MatchViewModel model = CreateModel();

        model.ApplyTurnFailure(new TimeoutException(), 1);

        Assert.True(model.NeedsReconnect);
    }

    [Fact]
    public void ApplyTurnFailure_LostResponse_LeavesActionNoticeHidden()
    {
        MatchViewModel model = CreateModel();

        model.ApplyTurnFailure(new TimeoutException(), 1);

        Assert.False(model.HasTurnError);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_HasOneExpulsionPrompts(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = Assert.Single(model.ExpulsionPrompts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesHeading(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        Assert.Equal(isTarget ? "Match.Expulsion.TargetNotice" : "Match.Expulsion.Notice", prompt.Heading);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesCanRespond(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        Assert.Equal(!isTarget, prompt.CanRespond);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesVisibleAfterVoting(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        Assert.Equal(isTarget ? null : (int?)1, visibleAfterVoting);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesCanRespondAfterVoting(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        Assert.Equal(isTarget ? null : (bool?)false, canRespondAfterVoting);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesCanHideAfterVoting(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        Assert.Equal(isTarget ? null : (bool?)true, canHideAfterVoting);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesVisibleAfterHiding(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        Assert.Equal(isTarget ? null : (int?)0, visibleAfterHiding);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesHasHidden(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        Assert.Equal(isTarget ? null : (bool?)true, hasHidden);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesVisibleAfterShowing(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        Assert.Equal(isTarget ? null : (int?)1, visibleAfterShowing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesCanHideAfterShowing(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        Assert.Equal(isTarget ? null : (bool?)true, canHideAfterShowing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_LeavesEmptyExpulsionPrompts(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        model.ApplyBoardAndHand(new MatchObservation
        {
            MatchId = matchId,
            Revision = 6,
            Players = pending.Players.Where(player => player.PlayerId != target).ToList(),
            ExpelledPlayerIds = [target],
            ExpelledByVotePlayerIds = [target],
            RecentMoves = [new() { ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }]
        }, null);

        Assert.Empty(model.ExpulsionPrompts);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesWasExpelledByVote(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        model.ApplyBoardAndHand(new MatchObservation
        {
            MatchId = matchId,
            Revision = 6,
            Players = pending.Players.Where(player => player.PlayerId != target).ToList(),
            ExpelledPlayerIds = [target],
            ExpelledByVotePlayerIds = [target],
            RecentMoves = [new() { ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }]
        }, null);

        Assert.Equal(isTarget, model.WasExpelledByVote);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesExitText(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        model.ApplyBoardAndHand(new MatchObservation
        {
            MatchId = matchId,
            Revision = 6,
            Players = pending.Players.Where(player => player.PlayerId != target).ToList(),
            ExpelledPlayerIds = [target],
            ExpelledByVotePlayerIds = [target],
            RecentMoves = [new() { ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }]
        }, null);

        Assert.Equal(isTarget ? "Match.Exit.ReturnHome" : "Match.Exit", model.ExitText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_MatchesText(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        model.ApplyBoardAndHand(new MatchObservation
        {
            MatchId = matchId,
            Revision = 6,
            Players = pending.Players.Where(player => player.PlayerId != target).ToList(),
            ExpelledPlayerIds = [target],
            ExpelledByVotePlayerIds = [target],
            RecentMoves = [new() { ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }]
        }, null);

        Assert.Equal("Expulsaron a Rafa por votación.", model.RecentMoves.First().Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_HasOneRecentMoves(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = model.ExpulsionPrompts.First();

        int? visibleAfterVoting = null;
        bool? canRespondAfterVoting = null;
        bool? canHideAfterVoting = null;
        int? visibleAfterHiding = null;
        bool? hasHidden = null;
        int? visibleAfterShowing = null;
        bool? canHideAfterShowing = null;
        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            visibleAfterVoting = model.ExpulsionPrompts.Count;
            prompt = model.ExpulsionPrompts.First();
            canRespondAfterVoting = prompt.CanRespond;
            canHideAfterVoting = prompt.CanHide;
            prompt.HideCommand.Execute(null);
            visibleAfterHiding = model.ExpulsionPrompts.Count;
            hasHidden = model.HasHiddenExpulsionPrompts;
            model.ShowExpulsionPromptsCommand.Execute(null);
            visibleAfterShowing = model.ExpulsionPrompts.Count;
            canHideAfterShowing = model.ExpulsionPrompts.First().CanHide;
        }

        model.ApplyBoardAndHand(new MatchObservation
        {
            MatchId = matchId,
            Revision = 6,
            Players = pending.Players.Where(player => player.PlayerId != target).ToList(),
            ExpelledPlayerIds = [target],
            ExpelledByVotePlayerIds = [target],
            RecentMoves = [new() { ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }]
        }, null);

        Assert.Single(model.RecentMoves);
    }

    [Theory]
    [InlineData("  Si\u0301, vamos.  ")]
    [InlineData("hello\nworld")]
    [InlineData("    ")]
    public void DraftMessage_InputChanges_MatchesDraftMessage(string input)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = input;

        Assert.Equal(input, model.DraftMessage);
    }

    [Theory]
    [InlineData("  Si\u0301, vamos.  ", "10/30")]
    [InlineData("hello\nworld", "11/30")]
    [InlineData("    ", "0/30")]
    public void DraftMessage_InputChanges_MatchesChatLengthLabel(string input, string count)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = input;

        Assert.Equal(count, model.ChatLengthLabel);
    }

    [Theory]
    [InlineData("  Si\u0301, vamos.  ", "")]
    [InlineData("hello\nworld", "Chat.InvalidCharacters")]
    [InlineData("    ", "")]
    public void DraftMessage_InputChanges_MatchesChatStatus(string input, string status)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = input;

        Assert.Equal(status, model.ChatStatus);
    }

    [Theory]
    [InlineData("  Si\u0301, vamos.  ", "")]
    [InlineData("hello\nworld", "Chat.InvalidCharacters")]
    [InlineData("    ", "")]
    public void DraftMessage_InputChanges_MatchesHasChatStatus(string input, string status)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = input;

        Assert.Equal(status.Length > 0, model.HasChatStatus);
    }

    [Theory]
    [InlineData(FailureKind.Timeout, false, "Lobby.ChatOutcomeUnknown")]
    [InlineData(FailureKind.DependencyUnavailable, true, "Lobby.MessageFailed")]
    public void ApplyChatSendResult_TechnicalFailure_DistinguishesUnconfirmedDelivery(
        FailureKind failure, bool suppressed, string expectedStatus)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        ClientResult<bool> result = ClientResult<bool>.TechnicalFailure(failure, suppressed);

        model.ApplyChatSendResult((0, 1), result);

        Assert.Equal(expectedStatus, model.ChatStatus);
    }

    [Theory]
    [InlineData(FailureKind.Timeout, false)]
    [InlineData(FailureKind.DependencyUnavailable, true)]
    public void ApplyChatSendResult_TechnicalFailure_PreservesDraft(FailureKind failure, bool suppressed)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        ClientResult<bool> result = ClientResult<bool>.TechnicalFailure(failure, suppressed);

        model.ApplyChatSendResult((0, 1), result);

        Assert.Equal("Una jugada", model.DraftMessage);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_MatchesDraftMessage()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        Assert.Equal("Una jugada", model.DraftMessage);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_RetainsChatStatus()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        Assert.NotEmpty(model.ChatStatus);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_RetainsChanges()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        Assert.NotEmpty(changes);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_ExcludesChanges()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        Assert.DoesNotContain(changes, state => state.Draft != "Una jugada");
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_ExcludesChangesChanges()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        Assert.DoesNotContain(changes, state => state.Counter != "10/30");
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_ChangesExcludesChanges()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        Assert.DoesNotContain(changes, state => state.Status.Length > 0);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_ChangesExcludesChanges7()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        Assert.DoesNotContain(changes, state => state.HasStatus);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_IncludesChanges()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        changes.Clear();
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.Success(true));

        Assert.Contains(changes, state => state.Property == nameof(MatchViewModel.DraftMessage));
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_ChangesExcludesChanges9()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        changes.Clear();
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.Success(true));


        Assert.DoesNotContain(changes, state => state.Draft.Length > 0);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_ChangesExcludesChanges10()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        changes.Clear();
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.Success(true));


        Assert.DoesNotContain(changes, state => state.Counter != "0/30");
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_ChangesExcludesChanges11()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        changes.Clear();
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.Success(true));


        Assert.DoesNotContain(changes, state => state.Status.Length > 0);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_ChangesExcludesChanges12()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        changes.Clear();
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.Success(true));


        Assert.DoesNotContain(changes, state => state.HasStatus);
    }

    [Fact]
    public void OversizedDraft_MatchReset_MatchesChatStatus()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = new string('a', MatchChatRules.MaximumInputLength + 1);

        Assert.Equal("Chat.TooLong", model.ChatStatus);
    }

    [Fact]
    public void OversizedDraft_MatchReset_MatchesChatLengthLabel()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = new string('a', MatchChatRules.MaximumInputLength + 1);

        Assert.Equal(">30/30", model.ChatLengthLabel);
    }

    [Fact]
    public void OversizedDraft_MatchReset_LeavesEmptyChatStatus()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = new string('a', MatchChatRules.MaximumInputLength + 1);

        model.Reset();

        Assert.Empty(model.ChatStatus);
    }

    [Fact]
    public void OversizedDraft_MatchReset_MatchesModelChatLengthLabel()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = new string('a', MatchChatRules.MaximumInputLength + 1);

        model.Reset();

        Assert.Equal("0/30", model.ChatLengthLabel);
    }

    [Fact]
    public void ApplyBoard_OtherPlayersTurnAndOwnRename_ConfirmsIsCurrentTurn()
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local, Username = "Ana", Token = "test-token", ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana" };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto" };
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = local, Players = [localPlayer, otherPlayer]
        });

        Assert.True(TestValue.Require(model.OwnPlayer).IsCurrentTurn);
    }

    [Fact]
    public void ApplyBoard_OtherPlayersTurnAndOwnRename_HasOnePlayers()
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local, Username = "Ana", Token = "test-token", ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana" };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto" };
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = local, Players = [localPlayer, otherPlayer]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = other,
            Players = [new() { PlayerId = local, Username = "AnaNueva" }, otherPlayer]
        });

        MatchPlayerRow own = Assert.Single(model.Players, row => row.IsMe);
    }

    [Fact]
    public void ApplyBoard_OtherPlayersTurnAndOwnRename_MatchesUsername()
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local, Username = "Ana", Token = "test-token", ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana" };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto" };
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = local, Players = [localPlayer, otherPlayer]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = other,
            Players = [new() { PlayerId = local, Username = "AnaNueva" }, otherPlayer]
        });

        MatchPlayerRow own = model.Players.First(row => row.IsMe);

        Assert.Equal("AnaNueva", own.Username);
    }

    [Fact]
    public void ApplyBoard_OtherPlayersTurnAndOwnRename_RejectsIsCurrentTurn()
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local, Username = "Ana", Token = "test-token", ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana" };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto" };
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = local, Players = [localPlayer, otherPlayer]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = other,
            Players = [new() { PlayerId = local, Username = "AnaNueva" }, otherPlayer]
        });

        MatchPlayerRow own = model.Players.First(row => row.IsMe);

        Assert.False(own.IsCurrentTurn);
    }

    [Fact]
    public void ApplyBoard_OtherPlayersTurnAndOwnRename_MatchesPlayerId()
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local, Username = "Ana", Token = "test-token", ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana" };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto" };
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = local, Players = [localPlayer, otherPlayer]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = other,
            Players = [new() { PlayerId = local, Username = "AnaNueva" }, otherPlayer]
        });

        _ = model.Players.First(row => row.IsMe);

        Assert.Equal(other, model.Players.First(row => row.IsCurrentTurn).PlayerId);
    }

    [Fact]
    public void ApplyBoard_OtherPlayersTurnAndOwnRename_HasOneModelPlayers()
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local, Username = "Ana", Token = "test-token", ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana" };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto" };
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = local, Players = [localPlayer, otherPlayer]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = other,
            Players = [new() { PlayerId = local, Username = "AnaNueva" }, otherPlayer]
        });

        _ = model.Players.First(row => row.IsMe);

        Assert.Single(model.Players, row => row.IsCurrentTurn);
    }

    [Fact]
    public void ApplyBoard_AuthoritativeExpulsion_HasOnePlayers()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid host = Guid.NewGuid();
        Guid peer = Guid.NewGuid();
        MatchBoardPlayer active = new() { PlayerId = host, Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = host,
            Players = [active, new() { PlayerId = peer, Username = "Beto" }]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = host, Players = [active],
            ExpelledPlayerIds = [peer], ExpelledByVotePlayerIds = [peer]
        });

        MatchPlayerRow expelled = Assert.Single(model.Players, row => row.IsUnavailable);
    }

    [Fact]
    public void ApplyBoard_AuthoritativeExpulsion_MatchesPlayerId()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid host = Guid.NewGuid();
        Guid peer = Guid.NewGuid();
        MatchBoardPlayer active = new() { PlayerId = host, Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = host,
            Players = [active, new() { PlayerId = peer, Username = "Beto" }]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = host, Players = [active],
            ExpelledPlayerIds = [peer], ExpelledByVotePlayerIds = [peer]
        });

        MatchPlayerRow expelled = model.Players.First(row => row.IsUnavailable);

        Assert.Equal(peer, expelled.PlayerId);
    }

    [Fact]
    public void ApplyBoard_AuthoritativeExpulsion_MatchesStatusText()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid host = Guid.NewGuid();
        Guid peer = Guid.NewGuid();
        MatchBoardPlayer active = new() { PlayerId = host, Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = host,
            Players = [active, new() { PlayerId = peer, Username = "Beto" }]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = host, Players = [active],
            ExpelledPlayerIds = [peer], ExpelledByVotePlayerIds = [peer]
        });

        MatchPlayerRow expelled = model.Players.First(row => row.IsUnavailable);

        Assert.Equal("Match.Player.Expelled", expelled.StatusText);
    }

    [Fact]
    public void ApplyBoard_AuthoritativeExpulsion_RejectsHasVoteButton()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid host = Guid.NewGuid();
        Guid peer = Guid.NewGuid();
        MatchBoardPlayer active = new() { PlayerId = host, Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = host,
            Players = [active, new() { PlayerId = peer, Username = "Beto" }]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = host, Players = [active],
            ExpelledPlayerIds = [peer], ExpelledByVotePlayerIds = [peer]
        });

        MatchPlayerRow expelled = model.Players.First(row => row.IsUnavailable);

        Assert.False(expelled.HasVoteButton);
    }

    [Fact]
    public void ApplyBoard_AuthoritativeExpulsion_RejectsIsCurrentTurn()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid host = Guid.NewGuid();
        Guid peer = Guid.NewGuid();
        MatchBoardPlayer active = new() { PlayerId = host, Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = host,
            Players = [active, new() { PlayerId = peer, Username = "Beto" }]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = host, Players = [active],
            ExpelledPlayerIds = [peer], ExpelledByVotePlayerIds = [peer]
        });

        MatchPlayerRow expelled = model.Players.First(row => row.IsUnavailable);

        Assert.False(expelled.IsCurrentTurn);
    }

    [Fact]
    public void ApplyBoard_MasterPlanWithZeroUses_ConfirmsApplyBoardAndHand()
    {
        MatchViewModel model = CreateModel();
        Guid local = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId, Revision = 1, CurrentTurnPlayerId = local,
            Players = [new MatchBoardPlayer { PlayerId = local, Username = "Ana" }]
        };
        MatchPrivateHand hand = new() { MatchId = matchId, PlayerId = local };

        Assert.True(model.ApplyBoardAndHand(board, hand));
    }

    [Fact]
    public void ApplyBoard_MasterPlanWithZeroUses_MatchesMasterPlanStatusText()
    {
        MatchViewModel model = CreateModel();
        Guid local = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId, Revision = 1, CurrentTurnPlayerId = local,
            Players = [new MatchBoardPlayer { PlayerId = local, Username = "Ana" }]
        };
        MatchPrivateHand hand = new() { MatchId = matchId, PlayerId = local };
        _ = model.ApplyBoardAndHand(board, hand);

        Assert.Equal("Match.Action.Unavailable", model.MasterPlanStatusText);
    }

    [Fact]
    public void ApplyBoard_MasterPlanWithZeroUses_ConfirmsModelApplyBoardAndHand()
    {
        MatchViewModel model = CreateModel();
        Guid local = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId, Revision = 1, CurrentTurnPlayerId = local,
            Players = [new MatchBoardPlayer { PlayerId = local, Username = "Ana" }]
        };
        MatchPrivateHand hand = new() { MatchId = matchId, PlayerId = local };
        _ = model.ApplyBoardAndHand(board, hand);

        board.Revision = 2;
        board.RecentMoves = [new MatchBoardMove
        {
            Revision = 2, PlayerId = local, ActionKind = MatchBoardActionKind.MasterPlan,
            CardNumbers = [30, 32], PilePosition = 1
        }];

        Assert.True(model.ApplyBoardAndHand(board, hand));
    }

    [Fact]
    public void ApplyBoard_MasterPlanWithZeroUses_MatchesModelMasterPlanStatusText()
    {
        MatchViewModel model = CreateModel();
        Guid local = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId, Revision = 1, CurrentTurnPlayerId = local,
            Players = [new MatchBoardPlayer { PlayerId = local, Username = "Ana" }]
        };
        MatchPrivateHand hand = new() { MatchId = matchId, PlayerId = local };
        _ = model.ApplyBoardAndHand(board, hand);

        board.Revision = 2;
        board.RecentMoves = [new MatchBoardMove
        {
            Revision = 2, PlayerId = local, ActionKind = MatchBoardActionKind.MasterPlan,
            CardNumbers = [30, 32], PilePosition = 1
        }];
        _ = model.ApplyBoardAndHand(board, hand);

        Assert.Equal("Match.Action.Spent", model.MasterPlanStatusText);
    }

    private static MatchViewModel CreateModel()
    {
        return new MatchViewModel(new FakeTextLocalizer());
    }

    private static ServiceProvider CreateBoardServices()
    {
        ServiceCollection services = new();
        services.AddVertigoClientNetworking();
        services.AddSingleton<ITextLocalizer>(new FakeTextLocalizer());
        services.AddSingleton<IClientErrorText, ClientErrorText>();
        services.AddSingleton<ISessionGuard, SessionGuard>();
        services.AddTransient<UiServices>();
        services.AddTransient<UiNavigationContext>();
        services.AddTransient<MatchBoardContext>();
        return services.BuildServiceProvider();
    }

    private sealed class FakeTextLocalizer : ITextLocalizer
    {
        public string Get(string key)
        {
            return key switch
            {
                "Match.Move.Placement" => "{0} jugó {1} · torre {2}",
                "Match.Move.MasterPlan" => "{0} usó un Plano Maestro: {1} · torre {2}",
                "Match.Move.Dismantle" => "{0} desmontó la torre {1}.",
                "Match.Move.LeftMatch" => "{0} salió de la partida.",
                "Match.Move.ExpelledByVote" => "Expulsaron a {0} por votación.",
                _ => key
            };
        }
    }
}
