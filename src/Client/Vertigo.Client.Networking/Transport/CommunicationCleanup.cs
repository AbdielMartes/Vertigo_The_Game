using System.ServiceModel;
using Vertigo.Client.Networking.Diagnostics;

namespace Vertigo.Client.Networking.Transport;

internal static class CommunicationCleanup
{
    internal static void CloseChannelAndFactory(ICommunicationObject? channel, ICommunicationObject? factory)
    {
        Close(channel);
        Close(factory);
    }

    internal static void Abort(ICommunicationObject? communicationObject)
    {
        if (communicationObject is not null)
        {
            try
            {
                communicationObject.Abort();
            }
            catch (Exception ex)
            {
                ClientDiagnostics.Log.CleanupFailed(nameof(Abort), ex.GetType().Name);
            }
        }
    }

    private static void Close(ICommunicationObject? communicationObject)
    {
        if (communicationObject is not null)
        {
            try
            {
                if (communicationObject.State == CommunicationState.Faulted)
                {
                    Abort(communicationObject);
                }
                else if (communicationObject.State != CommunicationState.Closed)
                {
                    communicationObject.Close();
                }
            }
            catch (Exception ex)
            {
                ClientDiagnostics.Log.CleanupFailed(nameof(Close), ex.GetType().Name);
                Abort(communicationObject);
            }
        }
    }
}
