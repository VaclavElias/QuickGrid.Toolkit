using System.Collections;
using System.Collections.Concurrent;

namespace QuickGrid.Toolkit.Core;

/// <summary>
/// Provides in-memory search across public readable properties of an object graph.
/// Simple leaf values are matched directly, while complex objects can be traversed up to the configured depth.
/// </summary>
public static class QuickSearchUtility
{
    /// <summary>
    /// Cache for type property information to improve reflection performance.
    /// This cache is safe to keep for the application lifetime as type metadata is immutable.
    /// </summary>
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertyCache = new();

    /// <summary>The word that joins two terms as alternatives.</summary>
    private const string OrOperator = "OR";

    private static readonly HashSet<Type> SimpleTypes =
    [
        typeof(string),
        typeof(decimal),
        typeof(DateTime),
        typeof(DateTimeOffset),
        typeof(TimeSpan),
        typeof(Guid)
    ];

    /// <summary>
    /// Searches an object's public readable properties for the specified query.
    /// Direct matching is performed only against simple leaf values such as strings, primitives, enums,
    /// and common scalar types. Complex properties are traversed when child-property searching is enabled.
    /// </summary>
    /// <typeparam name="T">The type of the object being searched.</typeparam>
    /// <param name="item">The object to search.</param>
    /// <param name="query">The search query string.</param>
    /// <param name="includeChildProperties">
    /// A value indicating whether nested complex properties should also be searched.
    /// When enabled, nested traversal is limited by <see cref="QuickSearchOptions.MaxSearchDepth"/>.
    /// </param>
    /// <returns><see langword="true"/> if the query matches any searchable value; otherwise, <see langword="false"/>.</returns>
    public static bool QuickSearch<T>(T item, string query, bool includeChildProperties = true)
    {
        var options = new QuickSearchOptions
        {
            IncludeChildProperties = includeChildProperties
        };

        return QuickSearch(item, query, options);
    }

    /// <summary>
    /// Searches an object's public readable properties for the specified query using configurable options.
    /// </summary>
    /// <typeparam name="T">The type of the object being searched.</typeparam>
    /// <param name="item">The object to search.</param>
    /// <param name="query">
    /// The search query string. Unless <see cref="QuickSearchOptions.EnableExclusionTerms"/> is off, a term
    /// prefixed with <c>-</c> rejects the items it matches: <c>london -manager</c> keeps London rows that say
    /// nothing about a manager.
    /// </param>
    /// <param name="options">
    /// Options that control matching behavior, nested traversal, root-level property inclusion and exclusion,
    /// and how multi-term queries are combined.
    /// </param>
    /// <returns><see langword="true"/> if the query matches any searchable value; otherwise, <see langword="false"/>.</returns>
    public static bool QuickSearch<T>(T item, string query, QuickSearchOptions options)
    {
        if (item is null || string.IsNullOrWhiteSpace(query)) return false;

        options ??= new QuickSearchOptions();

        return Matches(item, PrepareTerms(query, options), options);
    }

    /// <summary>
    /// Splits <paramref name="query"/> into the terms a search matches against.
    /// </summary>
    /// <remarks>
    /// Call this once per search, never once per row. The result depends only on the query and the options, so
    /// parsing it inside a per-item predicate repeats the same split, dedupe and allocation for every row in the
    /// grid. Pair it with <see cref="Matches{T}"/>; <see cref="QuickSearch{T}(T, string, QuickSearchOptions)"/>
    /// does both at once and is the right choice only when matching a single item.
    /// </remarks>
    internal static SearchTerm[] PrepareTerms(string query, QuickSearchOptions options)
    {
        if (options.ExactMatch)
        {
            return PrepareExactTerms(query, options);
        }

        var tokens = query.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        // Without an OR every term stands alone, so a repeated one can simply be dropped.
        if (!options.EnableOrOperator || !tokens.Any(IsOrOperator))
        {
            return tokens
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(token => CreateTerm(token, options))
                .ToArray();
        }

        // With one, nothing is dropped: in "a OR b a" the second "a" is a condition of its own, and removing it
        // as a duplicate would turn "(a or b) and a" into "a or b".
        var terms = new List<SearchTerm>(tokens.Length);

        for (var i = 0; i < tokens.Length; i++)
        {
            // OR is an operator only with an ordinary word on each side. First, last or next to an exclusion it
            // is text, which is also what keeps a search for the word itself possible.
            if (IsOrOperator(tokens[i]) && i + 1 < tokens.Length && terms.Count > 0 && !terms[^1].IsExcluded)
            {
                var alternative = CreateTerm(tokens[i + 1], options);

                if (!alternative.IsExcluded)
                {
                    terms.Add(alternative with { IsAlternative = true });
                    i++;

                    continue;
                }
            }

            terms.Add(CreateTerm(tokens[i], options));
        }

        return [.. terms];
    }

    /// <summary>
    /// Whether a token is the word that joins two terms as alternatives. Any case: between two words a literal
    /// "or" is not worth searching for, since it sits inside "director", "York" and half of everything else.
    /// </summary>
    private static bool IsOrOperator(string token) => token.Equals(OrOperator, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Exact match compares whole values, so the query is one term - unless it lists several values with
    /// <c>OR</c> between them, which may themselves contain spaces: <c>New York OR London</c>. Upper case only
    /// here: the query is a literal value, and "Profit or Loss" has to stay findable as one.
    /// </summary>
    private static SearchTerm[] PrepareExactTerms(string query, QuickSearchOptions options)
    {
        var whole = CreateTerm(query.Trim(), options);

        if (!options.EnableOrOperator || whole.IsExcluded)
        {
            return [whole];
        }

        var values = query.Split($" {OrOperator} ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (values.Length < 2)
        {
            return [whole];
        }

        return [.. values.Select((value, index) => new SearchTerm(value, IsExcluded: false, IsAlternative: index > 0))];
    }

    /// <summary>
    /// Reads the <c>-</c> exclusion prefix off a single token. Deduplication happens on the raw token, so
    /// <c>alice -alice</c> stays two terms - a contradiction that matches nothing, which is what it asked for.
    /// </summary>
    private static SearchTerm CreateTerm(string token, QuickSearchOptions options)
    {
        // A lone "-" is text, not a prefix with nothing behind it.
        if (!options.EnableExclusionTerms || token.Length < 2 || token[0] != '-')
        {
            return new SearchTerm(token, IsExcluded: false);
        }

        return new SearchTerm(token[1..], IsExcluded: true);
    }

    /// <summary>
    /// Matches one item against terms already produced by <see cref="PrepareTerms"/>.
    /// </summary>
    internal static bool Matches<T>(T item, SearchTerm[] terms, QuickSearchOptions options)
    {
        if (item is null || terms.Length == 0) return false;

        var requireAll = options.MultiTermOperator == SearchOperator.And;
        var hasIncluded = false;
        var anyIncludedMatched = false;

        // And mode reads the terms as groups of alternatives ("a OR b" is one group, a plain term a group of
        // one) and needs a match in each. This is whether the group being read has one yet.
        var groupMatched = true;

        // A plain loop rather than All/Any: those allocate a closure over the item on every row.
        foreach (var term in terms)
        {
            // An exclusion vetoes the item outright, in either operator mode: "-manager" is never one of the
            // alternatives an Or query is offering, it is a condition on whatever the alternatives find.
            if (term.IsExcluded)
            {
                if (MatchesObject(item, term.Text, typeof(T), 0, options)) return false;

                continue;
            }

            hasIncluded = true;

            if (!requireAll)
            {
                // With Or a match cannot return early, because a later exclusion still gets to veto.
                if (MatchesObject(item, term.Text, typeof(T), 0, options))
                {
                    anyIncludedMatched = true;
                }
            }
            else if (!term.IsAlternative)
            {
                // A new group starts here. The one before it is complete, and a group with no match settles it -
                // an exclusion could only have removed the item too.
                if (!groupMatched) return false;

                groupMatched = MatchesObject(item, term.Text, typeof(T), 0, options);
            }
            else if (!groupMatched)
            {
                groupMatched = MatchesObject(item, term.Text, typeof(T), 0, options);
            }
        }

        // Nothing but exclusions ("-salaried") keeps every item they did not veto. With And every group but the
        // last was checked on the way, so the last one decides.
        return !hasIncluded || (requireAll ? groupMatched : anyIncludedMatched);
    }

    private static bool MatchesObject(object item, string term, Type type, int depth, QuickSearchOptions options)
    {
        var properties = GetSearchableProperties(type, depth, options);

        foreach (var property in properties)
        {
            var value = property.GetValue(item);

            if (value is null || IsNonStringEnumerable(value))
            {
                continue;
            }

            if (IsSearchableLeafValue(value) && MatchesQuery(value, term, options))
            {
                return true;
            }

            if (ShouldTraverse(value, depth, options) && MatchesObject(value, term, value.GetType(), depth + 1, options))
            {
                return true;
            }
        }

        return false;
    }

    private static PropertyInfo[] GetSearchableProperties(Type type, int depth, QuickSearchOptions options)
    {
        var properties = PropertyCache.GetOrAdd(type, static t =>
            t.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                .Where(static property => property.CanRead && property.GetIndexParameters().Length == 0)
                .ToArray());

        // Nested levels are never filtered, and with no include/exclude list there is nothing to filter at the
        // root either. Returning the cached array in both cases avoids allocating one per item per search term.
        if (depth > 0 || (options.ColumnNames is null or { Count: 0 } && options.ExcludedColumns is null or { Count: 0 }))
        {
            return properties;
        }

        return properties
            .Where(property => IsIncludedProperty(property.Name, options))
            .ToArray();
    }

    private static bool IsIncludedProperty(string propertyName, QuickSearchOptions options)
    {
        if (options.ExcludedColumns?.Contains(propertyName, StringComparer.OrdinalIgnoreCase) == true)
        {
            return false;
        }

        if (options.ColumnNames is null || options.ColumnNames.Count == 0)
        {
            return true;
        }

        return options.ColumnNames.Contains(propertyName, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsSearchableLeafValue(object value)
    {
        var type = Nullable.GetUnderlyingType(value.GetType()) ?? value.GetType();

        return type.IsPrimitive || type.IsEnum || SimpleTypes.Contains(type);
    }

    private static bool IsNonStringEnumerable(object value)
        => value is IEnumerable && value is not string;

    private static bool ShouldTraverse(object value, int depth, QuickSearchOptions options)
    {
        if (!options.IncludeChildProperties || depth >= options.MaxSearchDepth)
        {
            return false;
        }

        if (IsSearchableLeafValue(value) || value is string || IsNonStringEnumerable(value))
        {
            return false;
        }

        var type = Nullable.GetUnderlyingType(value.GetType()) ?? value.GetType();

        return type.IsClass || type.IsValueType;
    }

    /// <summary>
    /// Determines whether a selected searchable leaf value matches the search query.
    /// </summary>
    /// <param name="value">The value to check.</param>
    /// <param name="query">The search query string.</param>
    /// <param name="options">Options for configuring the match behavior.</param>
    /// <returns><see langword="true"/> if the value matches the query; otherwise, <see langword="false"/>.</returns>
    private static bool MatchesQuery(object? value, string query, QuickSearchOptions options)
    {
        if (value is null) return false;

        var valueString = value.ToString();

        if (valueString is null) return false;

        var comparison = options.CaseSensitive
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        if (options.ExactMatch)
        {
            return valueString.Equals(query, comparison);
        }

        return valueString.Contains(query, comparison);
    }
}