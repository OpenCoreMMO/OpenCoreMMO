using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NeoServer.Data.Contexts;
using NeoServer.Data.Entities;
using NeoServer.Data.Interfaces;
using Serilog;

namespace NeoServer.Data.Repositories;

public class IpBansRepository : BaseRepository<IpBanEntity>, IIpBansRepository
{
    public IpBansRepository(DbContextOptions<NeoContext> contextOptions, ILogger logger) : base(contextOptions,
        logger)
    {
    }

    public async Task<IpBanEntity> ExistBan(string Ip)
    {
        await using var context = NewDbContext;

        // An address can have more than one active ban, e.g. when a ban is renewed before the old one has run out.
        // The one that lasts longest is the one to report; failing the lookup would fail every login from that address.
        return await context.IpBans
            .Where(x => x.Ip.Equals(Ip) && x.ExpiresAt.Date >= DateTime.UtcNow.Date)
            .OrderByDescending(x => x.ExpiresAt)
            .FirstOrDefaultAsync();
    }
}