using System.Runtime.Serialization;
using System.Text.Json;
using System.Xml.Linq;
using Vertigo.Contracts.Models;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class BoardContractsTests
{
    public static TheoryData<string> LegacyMembers => new()
    {
        "TrustDevice", "Accept", "InversionAvailable", "ClosedWithoutMoves", "InfrastructureSuspended"
    };

    [Theory]
    [MemberData(nameof(LegacyMembers))]
    public void Serialize_RenamedBoolean_WritesLegacyWcfMember(string member)
    {
        object contract = CreateContract(member);
        DataContractSerializer serializer = new(contract.GetType());
        using MemoryStream message = new();

        serializer.WriteObject(message, contract);
        message.Position = 0;
        XElement xml = XElement.Load(message);

        Assert.Equal(["true"], xml.Elements().Where(node => node.Name.LocalName == member).Select(node => node.Value));
    }

    [Theory]
    [MemberData(nameof(LegacyMembers))]
    public void Serialize_RenamedBoolean_WritesLegacyJsonMember(string member)
    {
        object contract = CreateContract(member);

        using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(contract));

        Assert.True(json.RootElement.GetProperty(member).GetBoolean());
    }

    private static object CreateContract(string member)
    {
        return member switch
        {
            "TrustDevice" => new AccessConfirmation { HasDeviceTrustConsent = true },
            "Accept" => new FriendshipDecision { IsAccepted = true },
            "InversionAvailable" => new MatchPrivateHand { IsInversionAvailable = true },
            "ClosedWithoutMoves" => new MatchRoundSummary { IsClosedWithoutMoves = true },
            "InfrastructureSuspended" => new MatchTurn { IsInfrastructureSuspended = true },
            _ => throw new ArgumentOutOfRangeException(nameof(member))
        };
    }
}
