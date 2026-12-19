using System;
using NeoServer.Domain.Common.Contracts.Creatures;
using NeoServer.Domain.Common.Creatures;
using NeoServer.Server.Common.Contracts.Network;

namespace NeoServer.Networking.Packets.Outgoing.Player;

public class PlayerStatusPacket : OutgoingPacket
{
    // The client debugs after 2,147,483,647 experience, so a player who has earned more is shown as having that much.
    private const long MaxExperienceShownByClient = 0x7FFFFFFF;

    private readonly IPlayer player;

    public PlayerStatusPacket(IPlayer player)
    {
        this.player = player;
    }

    public override void WriteToMessage(INetworkMessage message)
    {
        message.AddByte((byte)GameOutgoingPacketType.PlayerStatus);
        message.AddUInt16((ushort)Math.Min(ushort.MaxValue, player.HealthPoints));
        message.AddUInt16((ushort)Math.Min(ushort.MaxValue, player.MaxHealthPoints));
        message.AddUInt32((uint)player.FreeCapacity * 100);

        message.AddUInt32((uint)Math.Clamp(player.Experience, 0, MaxExperienceShownByClient));

        message.AddUInt16(player.Level);
        message.AddByte(player.LevelPercent);
        message.AddUInt16((ushort)Math.Min(ushort.MaxValue, player.Mana));
        message.AddUInt16((ushort)Math.Min(ushort.MaxValue, player.MaxMana));
        message.AddByte((byte)player.GetSkillLevel(SkillType.Magic));
        message.AddByte(player.GetSkillPercent(SkillType.Magic));

        message.AddByte(player.SoulPoints);
        message.AddUInt16(player.StaminaMinutes);
    }
}