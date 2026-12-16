using System.Linq;
using HermesProxy.Tests.Support;
using HermesProxy.World;
using HermesProxy.World.Enums;
using HermesProxy.World.Server.Packets;
using Xunit;

namespace HermesProxy.Tests.World.Client;

/// <summary>
/// A TBC 2.4.3 server sends both SMSG_SPELL_FAILURE (caster, spellId, reason) and
/// SMSG_SPELL_FAILED_OTHER (caster, spellId) when a cast is interrupted. Each already has its
/// modern counterpart, so each must go over once rather than becoming both modern packets.
/// </summary>
/// <remarks>Runs only under a 2.4.3 legacy build (HERMES_TEST_LEGACY_BUILD).</remarks>
public sealed class CastFailureTbcTests
{
    private const uint GreenMechanostrider = 17453;

    [Fact]
    public void InterruptedCast_GoesOutOnceAsEachFailurePacket_WithTheServersReason()
    {
        Assert.SkipUnless(LegacyVersion.ExpansionVersion == 2, "TBC 2.4.3 failure packet layouts");

        var harness = new LegacyHandlerHarness(recordClientPackets: true);
        var player = new WowGuid64(HighGuidTypeLegacy.Player, 0xBD);
        harness.SetActivePlayer(player);

        byte[] failure = LegacyPacketBuilder.Build(Opcode.SMSG_SPELL_FAILURE, packet =>
        {
            packet.WritePackedGuid(player);
            packet.WriteUInt32(GreenMechanostrider);
            packet.WriteUInt8((byte)SpellCastResultTBC.Moving);
        });
        byte[] failedOther = LegacyPacketBuilder.Build(Opcode.SMSG_SPELL_FAILED_OTHER, packet =>
        {
            packet.WritePackedGuid(player);
            packet.WriteUInt32(GreenMechanostrider);
        });

        harness.Deliver(Opcode.SMSG_SPELL_FAILURE, failure, harness.Client.HandleSpellFailedOther);
        harness.Deliver(Opcode.SMSG_SPELL_FAILED_OTHER, failedOther, harness.Client.HandleSpellFailedOther);

        var sent = harness.ClientWire.Sent.Select(s => s.Packet).ToArray();
        Assert.Equal(2, sent.Length);
        var spellFailure = Assert.IsType<SpellFailure>(Assert.Single(sent, p => p is SpellFailure));
        Assert.IsType<SpellFailedOther>(Assert.Single(sent, p => p is SpellFailedOther));
        Assert.Equal((ushort)SpellCastResultClassic.Moving, spellFailure.Reason);
    }
}
