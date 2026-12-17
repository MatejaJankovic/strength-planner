using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrengthPlanner.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Brings sessions started under the old 30-day limit down to the new one.
    ///
    /// The limit is applied when a session is refreshed, so without this a session that is never
    /// refreshed again - a phone that was not opened, or a copied token - would stay usable for up to
    /// thirty days. No session is lengthened: one that ends sooner keeps its time.
    ///
    /// The 75 minutes are written out rather than read from <c>RefreshTokenPolicy.DefaultIdleMinutes</c>:
    /// a migration records what was done once, and must not change meaning when the constant does.
    /// Nothing is restored on the way down; the old expiry times are not known any more and a shorter
    /// session is the safe side.
    /// </summary>
    public partial class ShortenLoginSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "LoginSessions"
                SET "ExpiresAtUtc" = now() + interval '75 minutes'
                WHERE "ExpiresAtUtc" > now() + interval '75 minutes';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
