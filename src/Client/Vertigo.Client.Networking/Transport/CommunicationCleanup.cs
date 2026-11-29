using System.ServiceModel;

namespace Vertigo.Client.Networking.Transport;

internal static class CommunicationCleanup
{
    internal static void CloseChannelAndFactory(ICommunicationObject? channel, ICommunicationObject? factory)
    {
        try
        {
            Close(channel);
        }
        finally
        {
            Close(factory);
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
                    communicationObject.Abort();
                }
                else
                {
                    communicationObject.Close();
                }
            }
            catch (CommunicationException)
            {
                communicationObject.Abort();
            }
            catch (TimeoutException)
            {
                communicationObject.Abort();
            }
        }
    }
}
