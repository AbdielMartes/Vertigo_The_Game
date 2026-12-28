using System.Globalization;
using System.ServiceModel;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Errors;

public sealed class ClientErrorTextTests
{
    public static TheoryData<string, string, string> LobbyFaultTranslations => new()
    {
        { "es", ServiceErrorCodes.LobbyNotFound, "No se encontró la sala." },
        { "en", ServiceErrorCodes.LobbyNotFound, "Lobby not found." },
        { "es", ServiceErrorCodes.LobbyFull, "La sala está llena." },
        { "en", ServiceErrorCodes.LobbyFull, "The lobby is full." },
        { "es", ServiceErrorCodes.LobbyAlreadyStarted,
            "La partida de esa sala ya comenzó." },
        { "en", ServiceErrorCodes.LobbyAlreadyStarted,
            "The match has already started." },
        { "es", ServiceErrorCodes.InvalidLobbyCapacity,
            "La capacidad de la sala no es válida." },
        { "en", ServiceErrorCodes.InvalidLobbyCapacity,
            "Invalid lobby capacity." }
    };

    [Theory]
    [MemberData(nameof(LobbyFaultTranslations))]
    public void FromException_LobbyFaultWithIndependentMessageKey_ShowsPublicTranslation(string language,
        string code, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        FaultException<ServiceFault> fault = new(new ServiceFault
        {
            ErrorCode = code, MessageKey = code switch
            {
                ServiceErrorCodes.LobbyNotFound => ServiceMessageKeys.LobbyNotFound,
                ServiceErrorCodes.LobbyFull => ServiceMessageKeys.LobbyFull,
                ServiceErrorCodes.LobbyAlreadyStarted => ServiceMessageKeys.LobbyAlreadyStarted,
                ServiceErrorCodes.InvalidLobbyCapacity => ServiceMessageKeys.InvalidLobbyCapacity,
                _ => throw new ArgumentOutOfRangeException(nameof(code))
            }
        });

        string message = errors.FromException(fault, "Error.Unknown");

        Assert.Equal(expected, message);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public void FromException_UnexpectedRankingFault_UsesPublicResource(string language)
    {
        TextLocalizer text = new(() => CultureInfo.GetCultureInfo(language));
        ClientErrorText errors = new(text);
        FaultException<ServiceFault> failure = new(new ServiceFault
        {
            ErrorCode = ServiceErrorCodes.UnexpectedError, MessageKey = ServiceMessageKeys.Unexpected
        });

        string shown = errors.FromException(failure, "Ranking.RefreshFailed");

        Assert.Equal(text.Get(ServiceMessageKeys.Unexpected), shown);
    }

    [Theory]
    [InlineData("es", "El servicio no puede completar esta operación ahora. Intenta más tarde.")]
    [InlineData("en", "The service cannot complete this operation right now. Try again later.")]
    public void FromResult_DatabaseUnavailable_ShowsLocalizedPublicMessage(string language, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        var result = ClientResult<bool>.TechnicalFailure(FailureKind.DependencyUnavailable);

        string shown = errors.FromResult(result, "Error.Unknown");

        Assert.Equal(expected, shown);
    }

    [Theory]
    [InlineData("es", "No perteneces a esta sala.")]
    [InlineData("en", "You are not a member of this lobby.")]
    public void FromException_LeaveMatchWithoutMembership_ShowsLocalizedRejection(string language, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        FaultException<ServiceFault> fault = new(new ServiceFault
        {
            ErrorCode = ServiceErrorCodes.LobbyNotMember, MessageKey = ServiceMessageKeys.LobbyNotMember
        });

        string shown = errors.FromException(fault, "Match.Exit.Failed");

        Assert.Equal(expected, shown);
    }

    [Theory]
    [InlineData("es", "No se encontró el jugador.")]
    [InlineData("en", "Player not found.")]
    public void FromResult_BlockTargetNotFound_ShowsLocalizedBusinessMessage(string language, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        ClientResult<bool> result = ClientResult<bool>.BusinessFailure(
            ServiceErrorCodes.UserNotFound, ServiceMessageKeys.UserNotFound);

        string message = errors.FromResult(result, "Social.BlockFailed");

        Assert.Equal(expected, message);
    }

    [Theory]
    [InlineData("en", "Access.Verification.DeliveryFailed",
        "We could not confirm the delivery. Request another code when available.")]
    [InlineData("en", "Access.Verification.RegistrationConfirmation",
        "We could not confirm registration. Try signing in before registering again.")]
    [InlineData("es", "Access.Verification.RegistrationConfirmation",
        "No pudimos confirmar el registro. Intenta iniciar sesión antes de volver a registrarte.")]
    public void FromResult_VerificationReplyTimesOut_ReportsUnconfirmedOutcome(string language, string operation,
        string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        ClientResult<bool> failure = ClientResult<bool>.TechnicalFailure(FailureKind.Timeout);

        string message = errors.FromResult(failure, operation);

        Assert.Equal(expected, message);
    }

    [Theory]
    [InlineData("es", true, "No se enviaron tus cambios. Intenta cuando vuelva el servicio.")]
    [InlineData("en", true, "Your changes were not sent. Try again when the service is available.")]
    [InlineData("es", false,
        "No pudimos confirmar si tus cambios se guardaron. Revisa tu perfil antes de volver a guardar.")]
    [InlineData("en", false,
        "We could not confirm whether your changes were saved. Check your profile before saving again.")]
    public void FromResult_ProfileTransportFailure_DistinguishesSuppressionFromLostReply(string language,
        bool wasSuppressed, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        ClientResult<bool> result = ClientResult<bool>.TechnicalFailure(FailureKind.ChannelClosed, wasSuppressed);

        string message = errors.FromResult(result, "Profile.SaveFailed");

        Assert.Equal(expected, message);
    }

    [Theory]
    [InlineData("es", "No pudimos enviar el código de verificación. Intenta más tarde.")]
    [InlineData("en", "We could not send the verification code. Try again later.")]
    public void FromResult_MailDeliveryFailed_ShowsLocalizedRetryMessage(string language, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        ClientResult<bool> failure = ClientResult<bool>.BusinessFailure(
            "AccessVerification.DeliveryFailed", "Access.Verification.DeliveryFailed");

        string message = errors.FromResult(failure, "Error.Unknown");

        Assert.Equal(expected, message);
    }

    [Theory]
    [InlineData("es", "No se pudo verificar la identidad del servicio. Contacta a soporte.")]
    [InlineData("en", "The service identity could not be verified. Contact support.")]
    public void FromResult_ServerIdentityFailure_ShowsLocalizedIdentityMessage(string language, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        ClientResult<bool> failure = ClientResult<bool>.TechnicalFailure(FailureKind.ServerIdentityFailure);

        string message = errors.FromResult(failure, "Error.Unknown");

        Assert.Equal(expected, message);
    }

    [Theory]
    [InlineData("es", "No podemos acceder a tu cuenta en este momento. Intenta más tarde.")]
    [InlineData("en", "We cannot access your account right now. Try again later.")]
    public void FromResult_AccountStorageUnavailable_ShowsAccountMessage(string language, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo(language)));
        ClientResult<bool> failure = ClientResult<bool>.TechnicalFailure(FailureKind.DependencyUnavailable);

        string message = errors.FromResult(failure, "Access.LoginFailed");

        Assert.Equal(expected, message);
    }

    [Fact]
    public void FromException_RankingStorageUnavailable_ShowsRefreshMessage()
    {
        TextLocalizer text = new(() => CultureInfo.GetCultureInfo("es"));
        ClientErrorText errors = new(text);
        FaultException<ServiceFault> exception = new(new ServiceFault
        {
            ErrorCode = ServiceErrorCodes.DependencyUnavailable, MessageKey = ServiceMessageKeys.DependencyUnavailable
        });

        string message = errors.FromException(exception, "Ranking.RefreshFailed");

        Assert.Equal("No pudimos actualizar la clasificación. Intenta más tarde.", message);
    }

    [Fact]
    public void FromResult_ServerUnreachable_DoesNotShowAccountUnavailable()
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo("en")));
        ClientResult<bool> failure = ClientResult<bool>.TechnicalFailure(FailureKind.ServerUnreachable);

        string message = errors.FromResult(failure, "Access.LoginFailed");

        Assert.Equal("Could not connect. Try again in a moment.", message);
    }

    [Theory]
    [InlineData(true, "No se enviaron tus cambios. Intenta cuando vuelva el servicio.")]
    [InlineData(false, "No pudimos confirmar si tus cambios se guardaron. Revisa tu perfil antes de volver a guardar.")]
    public void FromResult_ProfileStorageFailure_ReflectsWhetherRequestWasSuppressed(bool suppressed, string expected)
    {
        ClientErrorText errors = new(new TextLocalizer(() => CultureInfo.GetCultureInfo("es")));
        ClientResult<bool> failure = ClientResult<bool>.TechnicalFailure(FailureKind.DependencyUnavailable, suppressed);

        string message = errors.FromResult(failure, "Profile.SaveFailed");

        Assert.Equal(expected, message);
    }

    [Fact]
    public void FromResult_ProfileDataRejected_PreservesBusinessMessage()
    {
        TextLocalizer text = new(() => CultureInfo.GetCultureInfo("en"));
        ClientErrorText errors = new(text);
        ClientResult<bool> failure = ClientResult<bool>.BusinessFailure(
            ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);

        string message = errors.FromResult(failure, "Profile.SaveFailed");

        Assert.Equal(text.Get(ServiceMessageKeys.InvalidData), message);
    }

    [Theory]
    [InlineData("es", "La sala no tiene una partida activa.")]
    [InlineData("en", "The lobby does not have an active match.")]
    public void FromResult_PrivateHandRequestedBeforeStart_ShowsThatNoMatchIsActive(string culture, string expected)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            ClientErrorText localizer = new(new TextLocalizer());
            ClientResult<bool> result = ClientResult<bool>.BusinessFailure(
                ServiceErrorCodes.MatchNotActive, ServiceMessageKeys.MatchNotActive);

            string message = localizer.FromResult(result, "Error.Unknown");

            Assert.Equal(expected, message);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es-MX", "El mensaje contiene lenguaje no permitido.")]
    [InlineData("en-US", "The message contains language that is not allowed.")]
    public void FromResult_BlockedChatLanguage_ReturnsLocalizedExplanation(string cultureName, string expected)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            ClientErrorText errors = new(new TextLocalizer());
            ClientResult<bool> failed = ClientResult<bool>.BusinessFailure(
                ServiceErrorCodes.ChatLanguageBlocked, ServiceMessageKeys.ChatLanguageBlocked);

            Assert.StartsWith(expected, errors.FromResult(failed, "Error.Unknown"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void FromResult_Timeout_RejectsIsNullOrWhiteSpace()
    {
        ClientErrorText errors = new(new TextLocalizer());
        ClientResult<bool> failed = ClientResult<bool>.TechnicalFailure(FailureKind.Timeout);

        string message = errors.FromResult(failed, "Error.Unknown");

        Assert.False(string.IsNullOrWhiteSpace(message));
    }

    [Fact]
    public void FromResult_Timeout_ChangesMessage()
    {
        ClientErrorText errors = new(new TextLocalizer());
        ClientResult<bool> failed = ClientResult<bool>.TechnicalFailure(FailureKind.Timeout);

        string message = errors.FromResult(failed, "Error.Unknown");

        Assert.NotEqual("Error.Timeout", message);
    }

    [Fact]
    public void IsUnauthorized_BusinessFailure_ReturnsTrue()
    {
        ClientErrorText errors = new(new TextLocalizer());
        ClientResult<bool> failed = ClientResult<bool>.BusinessFailure(
            ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized);

        Assert.True(errors.IsUnauthorized(failed));
    }

    [Fact]
    public void IsUnauthorized_OtherFailure_ReturnsFalse()
    {
        ClientErrorText errors = new(new TextLocalizer());
        ClientResult<bool> failed = ClientResult<bool>.BusinessFailure(
            ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);

        Assert.False(errors.IsUnauthorized(failed));
    }

    [Fact]
    public void FromException_ServerFault_ReturnsNonblankMessage()
    {
        ClientErrorText errors = new(new TextLocalizer());
        ServiceFault fault = new()
        {
            ErrorCode = ServiceErrorCodes.LobbyNotFound,
            MessageKey = ServiceMessageKeys.LobbyNotFound
        };
        FaultException<ServiceFault> exception = new(fault);

        string message = errors.FromException(exception, "Error.Unknown");

        Assert.False(string.IsNullOrWhiteSpace(message));
    }

    [Fact]
    public void FromException_ServerFault_TranslatesMessageKey()
    {
        ClientErrorText errors = new(new TextLocalizer());
        ServiceFault fault = new()
        {
            ErrorCode = ServiceErrorCodes.LobbyNotFound,
            MessageKey = ServiceMessageKeys.LobbyNotFound
        };
        FaultException<ServiceFault> exception = new(fault);

        string message = errors.FromException(exception, "Error.Unknown");

        Assert.NotEqual(fault.MessageKey, message);
    }
}
