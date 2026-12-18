using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NeoServer.Data.Contexts;
using NeoServer.Data.Entities;
using NeoServer.Domain.Common.Combat.Enums;
using NeoServer.Domain.Creatures.Player;
using NeoServer.Domain.Creatures.Player.Modes;
using NeoServer.E2E.Tests.Login;

namespace NeoServer.E2E.Tests.Harness;

internal static class E2ETestDataSeeder
{
    private const byte PlayerGroupId = 1;
    private const byte GamemasterGroupId = 4;
    private const byte GodGroupId = 6;

    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        var context = services.GetRequiredService<NeoContext>();

        var accountExists = await context.Accounts
            .AnyAsync(account => account.AccountName == LoginTestCredentials.Account, cancellationToken);

        if (accountExists)
        {
            return;
        }

        var account = new AccountEntity
        {
            AccountName = LoginTestCredentials.Account,
            EmailAddress = LoginTestCredentials.Account,
            Password = LoginTestCredentials.Password,
            AllowManyOnline = true,
            PremiumTimeEndAt = DateTime.UtcNow.AddDays(30),
            CreatedAt = DateTime.UtcNow
        };

        context.Accounts.Add(account);
        await context.SaveChangesAsync(cancellationToken);

        // Characters stay online between tests, so each one logs in on a tile of its own and keeps clear
        // of the tiles other tests rely on.
        context.Players.Add(CreatePlayer(account.Id, LoginTestCredentials.CharacterName, PlayerGroupId, 1003, 1016));
        context.Players.Add(CreatePlayer(account.Id, LoginTestCredentials.GamemasterCharacterName, GamemasterGroupId, 1006, 1019));
        context.Players.Add(CreatePlayer(account.Id, LoginTestCredentials.GodCharacterName, GodGroupId, 1006, 1020));
        await context.SaveChangesAsync(cancellationToken);
    }

    private static PlayerEntity CreatePlayer(int accountId, string name, byte groupId, int positionX, int positionY)
    {
        return new PlayerEntity
        {
            AccountId = accountId,
            TownId = 1,
            WorldId = 1,
            Name = name,
            Group = groupId,
            Capacity = 12770,
            Level = 8,
            Health = 185,
            MaxHealth = 185,
            Mana = 90,
            MaxMana = 90,
            ManaSpent = 0,
            Soul = 100,
            MaxSoul = 100,
            StaminaMinutes = 2520,
            Online = false,
            PosX = positionX,
            PosY = positionY,
            PosZ = 7,
            LookType = 131,
            LookBody = 69,
            LookFeet = 95,
            LookHead = 78,
            LookLegs = 58,
            SkillAxe = 10,
            SkillClub = 10,
            SkillSword = 10,
            SkillDist = 10,
            SkillShielding = 10,
            SkillFishing = 10,
            SkillFist = 10,
            MagicLevel = 10,
            Experience = 4200,
            ChaseMode = ChaseMode.Stand,
            FightMode = FightMode.Attack,
            Gender = Gender.Male,
            Vocation = 4,
            Skull = Skull.None,
            BankAmount = 0,
            Conditions = null
        };
    }
}
