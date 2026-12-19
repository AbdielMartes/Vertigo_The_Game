using System;
using System.ServiceModel;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.Utilities.Localization.Services;

public sealed class ClientErrorText : IClientErrorText
{
    private const string ProfileSaveFailed = "Profile.SaveFailed";
    private readonly ITextLocalizer _localizer;

    public ClientErrorText(ITextLocalizer localizer)
    {
        _localizer = localizer;
    }

    public string FromResult<T>(ClientResult<T> result, string fallbackKey)
    {
        string key = result.Failure == FailureKind.Business && !string.IsNullOrWhiteSpace(result.MessageKey)
            ? result.MessageKey : GetResultMessageKey(result, fallbackKey);
        return _localizer.Get(key);
    }

    private static string GetResultMessageKey<T>(ClientResult<T> result, string fallbackKey)
    {
        return fallbackKey switch
        {
            ProfileSaveFailed => GetProfileSaveMessageKey(result),
            "Access.Verification.RegistrationConfirmation" => IsReplyUnknown(result)
                ? "Access.Verification.RegistrationUnconfirmed"
                : GetTechnicalMessageKey(result.Failure, "Access.RegistrationFailed"),
            "Access.Verification.RetryPreviousCode" => IsReplyUnknown(result)
                ? "Access.Verification.RetryPreviousCode"
                : GetTechnicalMessageKey(result.Failure, "Access.Verification.DeliveryFailed"),
            "Access.Verification.DeliveryFailed" when IsReplyUnknown(result)
                => "Access.Verification.DeliveryUnconfirmed",
            _ => GetTechnicalMessageKey(result.Failure, fallbackKey)
        };
    }

    private static bool IsReplyUnknown<T>(ClientResult<T> result)
    {
        return result.HasUnconfirmedOutcome && result.Failure is (FailureKind.Timeout or FailureKind.TransportFailure
            or FailureKind.ChannelClosed or FailureKind.ChannelFaulted);
    }

    private static string GetProfileSaveMessageKey<T>(ClientResult<T> result)
    {
        string key;
        if (result.WasRequestSuppressed)
        {
            key = "Profile.SaveNotSent";
        }
        else if (result.HasUnconfirmedOutcome && result.Failure is (FailureKind.DependencyUnavailable
            or FailureKind.Timeout or FailureKind.TransportFailure or FailureKind.ChannelClosed
            or FailureKind.ChannelFaulted or FailureKind.Unexpected))
        {
            key = "Profile.SaveUnconfirmed";
        }
        else
        {
            key = GetTechnicalMessageKey(result.Failure, ProfileSaveFailed);
        }

        return key;
    }

    public string FromException(Exception exception, string fallbackKey)
    {
        string key = exception is FaultException<ServiceFault> fault
            && !string.IsNullOrWhiteSpace(fault.Detail?.MessageKey)
            ? GetFaultMessageKey(fault.Detail.MessageKey, fallbackKey)
            : GetTechnicalMessageKey(CommunicationFailureClassifier.Classify(exception), fallbackKey);
        return _localizer.Get(key);
    }

    public bool IsUnauthorized<T>(ClientResult<T> result)
    {
        return result.Failure == FailureKind.Business
            && result.ErrorCode == ServiceErrorCodes.Unauthorized;
    }

    public bool IsUnauthorized(Exception exception)
    {
        return exception is FaultException<ServiceFault> fault
            && fault.Detail?.ErrorCode == ServiceErrorCodes.Unauthorized;
    }

    private static string GetTechnicalMessageKey(FailureKind failure, string fallbackKey)
    {
        return failure switch
        {
            FailureKind.DependencyUnavailable => GetDependencyMessageKey(fallbackKey),
            FailureKind.Timeout => "Error.Timeout",
            FailureKind.MessageLimit => "Error.MessageLimit",
            FailureKind.ServerUnreachable => "Error.Connection",
            FailureKind.ProtocolFailure or FailureKind.SerializationFailure => "Error.ProtocolFailure",
            FailureKind.TransportFailure or FailureKind.ChannelClosed or FailureKind.ChannelFaulted
                => "Error.TransportFailure",
            _ => GetSecurityOrConfigurationMessageKey(failure) ?? fallbackKey
        };
    }

    private static string GetFaultMessageKey(string key, string fallbackKey)
    {
        return key == ServiceMessageKeys.DependencyUnavailable ? GetDependencyMessageKey(fallbackKey) : key;
    }

    private static string GetDependencyMessageKey(string fallbackKey)
    {
        return fallbackKey switch
        {
            "Access.LoginFailed" => "Access.AccountUnavailable",
            "Access.RegistrationFailed" => "Access.RegistrationUnavailable",
            "Profile.LoadFailed" or ProfileSaveFailed or "Ranking.RefreshFailed"
                or "Play.CreateUnavailable" or "Play.JoinUnavailable" or "Social.FriendsFailed" => fallbackKey,
            _ => ServiceMessageKeys.DependencyUnavailable
        };
    }

    private static string? GetSecurityOrConfigurationMessageKey(FailureKind failure)
    {
        return failure switch
        {
            FailureKind.SecurityFailure => "Error.SecureConnection",
            FailureKind.CertificateFailure => "Error.Certificate",
            FailureKind.ServerIdentityFailure => "Error.ServerIdentity",
            FailureKind.ConfigurationFailure => "Error.ConnectionConfiguration",
            _ => null
        };
    }
}
