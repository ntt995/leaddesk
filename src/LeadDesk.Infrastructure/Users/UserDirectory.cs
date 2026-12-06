using LeadDesk.Application.Users;
using LeadDesk.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace LeadDesk.Infrastructure.Users;

internal sealed class UserDirectory(LeadDeskDbContext db) : IUserDirectory
{
    public async Task<CurrentUser> EnsureAsync(UserIdentity identity, CancellationToken cancellationToken)
    {
        // Validates the values and supplies the id used only when this is the first sign-in.
        var candidate = User.Register(identity.Subject, identity.DisplayName, identity.Email);

        // Interpolated values become parameters. Must not be composed: PostgreSQL rejects INSERT in a subquery.
        var ids = await db.Database.SqlQuery<Guid>($"""
            INSERT INTO users (id, subject, display_name, email)
            VALUES ({candidate.Id}, {candidate.Subject}, {candidate.DisplayName}, {candidate.Email})
            ON CONFLICT (subject) DO UPDATE
                SET display_name = EXCLUDED.display_name, email = EXCLUDED.email
            RETURNING id AS "Value"
            """).ToListAsync(cancellationToken);

        return new CurrentUser(ids.Single(), candidate.DisplayName, candidate.Email);
    }
}
