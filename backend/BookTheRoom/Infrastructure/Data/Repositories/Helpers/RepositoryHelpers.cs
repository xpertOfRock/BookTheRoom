using Npgsql;

namespace Infrastructure.Data.Repositories.Helpers
{
    /// <summary>
    /// Pieces shared by the repositories: reading list filters from the query string, text search,
    /// sorting, paging and recognising conflicts reported by PostgreSQL.
    /// </summary>
    public static class RepositoryHelpers
    {
        // The admin page loads all hotels at once (1000); anything above is a mistake or an attack.
        public const int MaxPageSize = 1000;

        // Escape character for the patterns built by ContainsPattern.
        public const string LikeEscape = "\\";

        // ---- Filters from the query string ----

        /// <summary>"Spain, Italy,,Spain" → ["Spain", "Italy"].</summary>
        public static List<string> SplitList(string? values) =>
            string.IsNullOrWhiteSpace(values)
                ? []
                : values.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToList();

        /// <summary>Invalid values are ignored instead of failing the whole request with 500.</summary>
        public static List<int> ParseInts(string? values) =>
            SplitList(values)
                .Select(v => int.TryParse(v, out var number) ? number : (int?)null)
                .OfType<int>()
                .Distinct()
                .ToList();

        /// <summary>Names are case-insensitive; unknown names and numbers outside the enum are ignored.</summary>
        public static List<TEnum> ParseEnums<TEnum>(string? values) where TEnum : struct, Enum =>
            SplitList(values)
                .Select(v => Enum.TryParse<TEnum>(v, true, out var value) && Enum.IsDefined(value) ? value : (TEnum?)null)
                .OfType<TEnum>()
                .Distinct()
                .ToList();

        // ---- Search ----

        /// <summary>
        /// Pattern for ILIKE that finds the text anywhere, or null if there is nothing to search.
        /// % and _ typed by the user are searched literally; use it with <see cref="LikeEscape"/>.
        /// </summary>
        public static string? ContainsPattern(string? search) =>
            string.IsNullOrWhiteSpace(search)
                ? null
                : $"%{search.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";

        public static IQueryable<T> WhereIf<T>(this IQueryable<T> query, Expression<Func<T, bool>> predicate, bool condition) =>
            condition ? query.Where(predicate) : query;

        // ---- Sorting and paging ----

        /// <summary>Anything but "desc" sorts in ascending order.</summary>
        public static IOrderedQueryable<T> SortBy<T>(this IQueryable<T> query, Expression<Func<T, object>> key, string? order) =>
            string.Equals(order, "desc", StringComparison.OrdinalIgnoreCase)
                ? query.OrderByDescending(key)
                : query.OrderBy(key);

        public static (int Page, int PageSize) NormalizePaging(int page, int pageSize) =>
            (Math.Max(page, 1), Math.Clamp(pageSize, 1, MaxPageSize));

        public static IQueryable<T> Paginate<T>(this IQueryable<T> query, int page, int pageSize)
        {
            (page, pageSize) = NormalizePaging(page, pageSize);
            return query.Skip((page - 1) * pageSize).Take(pageSize);
        }

        /// <summary>
        /// Counts all rows of the query and reads one page of it. Two statements, so the count and the page
        /// may disagree if hotels are added in between; for a catalogue this is acceptable.
        /// </summary>
        public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
            this IQueryable<T> query, int page, int pageSize, CancellationToken token = default)
        {
            (page, pageSize) = NormalizePaging(page, pageSize);

            var total = await query.CountAsync(token);
            var items = total > (page - 1) * pageSize
                ? await query.Paginate(page, pageSize).ToListAsync(token)
                : [];

            return new PagedResult<T>(items, total, page, pageSize);
        }

        // ---- Errors ----

        // Conflicts caused by concurrent requests:
        //  - 40001: serialization failure between Serializable transactions;
        //  - 23P01: exclusion constraint violation (e.g. overlapping room bookings);
        //  - 40P01: deadlock. Parallel inserts that violate an exclusion constraint wait for each other,
        //    and PostgreSQL may end that by cancelling one of them.
        // EF wraps them into DbUpdateException on SaveChanges; Commit throws them directly.
        public static bool IsConcurrencyConflict(Exception ex)
        {
            for (var current = ex; current is not null; current = current.InnerException)
            {
                if (current is PostgresException
                    {
                        SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.ExclusionViolation or PostgresErrorCodes.DeadlockDetected
                    })
                    return true;
            }

            return false;
        }
    }
}
