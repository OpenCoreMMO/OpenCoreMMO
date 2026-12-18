using System;
using System.Collections.Generic;

namespace NeoServer.Data.Entities;

public sealed class AccountEntity
{
    public AccountEntity()
    {
        Players = new HashSet<PlayerEntity>();
    }

    public int Id { get; set; }
    public string AccountName { get; set; }
    public string EmailAddress { get; set; }
    public string Password { get; set; }
    public DateTime? PremiumTimeEndAt { get; set; }
    public string Secret { get; set; }
    public bool AllowManyOnline { get; set; }
    public DateTime? BanishedAt { get; set; }
    public DateTime? BanishedEndAt { get; set; }
    public string BanishmentReason { get; set; }
    public uint? BannedBy { get; set; }

    public ICollection<PlayerEntity> Players { get; set; }
    public ICollection<AccountVipListEntity> VipList { get; set; }

    public DateTime CreatedAt { get; set; }

    public bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(EmailAddress) &&
               !string.IsNullOrWhiteSpace(Password);
    }

    /// <summary>
    ///     Tells whether the account is banished at the given moment. A banishment without an end date is permanent;
    ///     one with an end date lasts until that moment, and an account is no longer banished once it has passed.
    /// </summary>
    /// <param name="utcNow">The moment to check, in UTC.</param>
    public bool IsBanished(DateTime utcNow)
    {
        return BanishedAt is not null && (BanishedEndAt is null || BanishedEndAt > utcNow);
    }
}