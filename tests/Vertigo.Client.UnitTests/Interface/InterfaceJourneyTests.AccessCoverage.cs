using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    private const string UnexpectedLogoutMarker = "fixture-private-logout-message";

    [Fact]
    public async Task Register_PastedMatrixLiteral_DoesNotDispatchRegistration()
    {
        const string MatrixLiteral = "x' OR '1'='1";
        int calls = await ReadAsync(async ui =>
        {
            await ui.InitializeAccessAsync();
            ui.Access.ShowRegistrationCommand.Execute(null);
            ui.Access.RegisterEmail = "matrix@example.test";
            ui.Access.RegisterPassword = Password;
            ui.Access.ConfirmPassword = Password;
            TextBox username = ui.Control<TextBox>("txtRegisterUsername");
            username.Focus();
            await ui.Window.Clipboard!.SetTextAsync(MatrixLiteral);

            username.Paste();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            if (ui.Access.RegisterUsername != MatrixLiteral)
            {
                throw new InvalidOperationException("The clipboard did not deliver the matrix input to the form.");
            }

            await ui.ClickAsync(ui.Access.RegisterCommand);

            return ui.Accounts.RegistrationCalls;
        });

        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Login_EmptyUsername_DoesNotSendCredentials()
    {
        int calls = await ReadAsync(async ui =>
        {
            int requests = 0;
            await ui.InitializeAccessAsync();
            ui.Sessions.Begin = _ =>
            {
                requests++;
                return ClientResult<SignInStep>.TechnicalFailure(FailureKind.Unexpected);
            };
            ui.Control<TextBox>("txtAccessPassword").Text = Password;

            await ui.ClickAsync(ui.Access.LoginCommand);

            return requests;
        });

        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData("Email", "not-an-address", "InvalidFormat")]
    [InlineData("Password", "abc", "TooShort")]
    [InlineData("Username", "Builder'One", "InvalidFormat")]
    public async Task Register_InvalidField_ShowsFieldValidation(string field, string invalidValue, string error)
    {
        bool visible = await ReadAsync(async ui =>
        {
            await ui.InitializeAccessAsync();
            ui.Access.ShowRegistrationCommand.Execute(null);
            ui.Access.RegisterUsername = field == "Username" ? invalidValue : "Builder";
            ui.Access.RegisterEmail = field == "Email" ? invalidValue : "builder@example.test";
            ui.Access.RegisterPassword = field == "Password" ? invalidValue : "Fixture1!";
            ui.Access.ConfirmPassword = ui.Access.RegisterPassword;
            ui.Layout();

            await ui.ClickAsync(ui.Access.RegisterCommand);

            return ui.ShowsText(ui.Text.Get($"Access.Validation.{field}.{error}"));
        });

        Assert.True(visible);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Logout_RevokedSessionOrUnexpectedFailure_ReturnsToAccess(bool unexpectedFailure)
    {
        NavigationPage current = await ReadAsync(async ui =>
        {
            await LogoutFromHomeAsync(ui, unexpectedFailure);
            return ui.Navigation.CurrentPage;
        });

        Assert.Equal(NavigationPage.Access, current);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Logout_RevokedSessionOrUnexpectedFailure_ClearsLocalIdentity(bool unexpectedFailure)
    {
        long? active = await ReadAsync(async ui =>
        {
            await LogoutFromHomeAsync(ui, unexpectedFailure);
            return ui.SessionGeneration;
        });

        Assert.Null(active);
    }

    [Fact]
    public async Task Logout_UnexpectedFailure_LogsTypeWithoutPrivateMessage()
    {
        using LogoutEvents events = new();
        await ReadAsync(async ui =>
        {
            await LogoutFromHomeAsync(ui, unexpectedFailure: true);
            return ui.Navigation.CurrentPage;
        });

        Assert.Contains(events.Failures, payload => Equals(payload[1], nameof(InvalidOperationException))
            && !payload.Any(value => value?.ToString()?.Contains(UnexpectedLogoutMarker, StringComparison.Ordinal)
                == true));
    }

    private static async Task LogoutFromHomeAsync(InterfaceSession ui, bool unexpectedFailure)
    {
        await ui.InitializeAccessAsync();
        await EnterHomeAsync(ui, guest: true);
        ui.Sessions.EndSession = unexpectedFailure
            ? () => throw new InvalidOperationException(UnexpectedLogoutMarker)
            : () => ClientResult<bool>.BusinessFailure(ServiceErrorCodes.Unauthorized,
                ServiceMessageKeys.Unauthorized);

        await ui.ClickAsync(ui.Home.LogoutCommand);
    }

    private sealed class LogoutEvents : EventListener
    {
        internal ConcurrentQueue<IReadOnlyList<object?>> Failures { get; } = new();

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == "Vertigo-Client")
            {
                EnableEvents(eventSource, EventLevel.Error);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventArgs)
        {
            if (eventArgs.EventId == 3105 && eventArgs.Payload is { Count: 4 } payload
                && Equals(payload[0], "LogoutAsync"))
            {
                Failures.Enqueue(payload);
            }
        }
    }
}
