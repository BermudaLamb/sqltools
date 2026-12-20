using System.Collections;
using System.Reflection;
using System.Text.Json;
using SqlTools.Breakdowns.SqlServer;
using SqlTools.EFCore.Abstractions;
using SqlTools.EFCore.Models;
using SqlTools.SqlBreakdown.Classes;

namespace SqlTools.EFCore.Services;

/// <summary>
/// Implementation of IQueryBreakdownMapper for converting between QueryBreakdown and QueryBreakdownEntity.
/// </summary>
public class QueryBreakdownMapper : IQueryBreakdownMapper
{
    /// <summary>
    /// Converts a QueryBreakdown (SQL Tools) to a QueryBreakdownEntity (EF Core).
    /// </summary>
    public QueryBreakdownEntity MapToEntity(QueryBreakdown queryBreakdown)
    {
        ArgumentNullException.ThrowIfNull(queryBreakdown);

        var entity = new QueryBreakdownEntity
        {
            SelectClause = queryBreakdown.SelectClause?.Clause,
            SelectClauseComment = queryBreakdown.SelectClause?.Comment,
            FromClause = queryBreakdown.FromClause?.Clause,
            FromClauseComment = queryBreakdown.FromClause?.Comment,
            WhereClause = queryBreakdown.WhereClause?.Clause,
            WhereClauseComment = queryBreakdown.WhereClause?.Comment,
            GroupByClause = queryBreakdown.GroupByClause?.Clause,
            GroupByClauseComment = queryBreakdown.GroupByClause?.Comment,
            HavingClause = queryBreakdown.HavingClause?.Clause,
            HavingClauseComment = queryBreakdown.HavingClause?.Comment,
            OrderByClause = queryBreakdown.OrderByClause?.Clause,
            OrderByClauseComment = queryBreakdown.OrderByClause?.Comment,
            OffsetClause = queryBreakdown.OffsetClause?.Clause,
            OffsetClauseComment = queryBreakdown.OffsetClause?.Comment,
            FetchClause = queryBreakdown.FetchClause?.Clause,
            FetchClauseComment = queryBreakdown.FetchClause?.Comment,
            WithClause = queryBreakdown.GetWithClauseValue(),
            RawSql = queryBreakdown.RawSql,
            SetupClausesJson = SerializeList(queryBreakdown.SetupClauses),
            FinishClausesJson = SerializeArrayList(queryBreakdown.FinishClauses),
            ParametersJson = SerializeDictionary(queryBreakdown.Parameters),
            BreakdownType = TypeName(queryBreakdown.GetType()),
            DialectClausesJson = SerializeDialectClauses(queryBreakdown),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        return entity;
    }

    /// <summary>
    /// Converts a QueryBreakdownEntity (EF Core) back to a QueryBreakdown (SQL Tools).
    /// </summary>
    public QueryBreakdown MapToDomainModel(QueryBreakdownEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var queryBreakdown = CreateBreakdown(entity.BreakdownType);

        // Set clause properties
        ApplyClause(queryBreakdown.SelectClause, entity.SelectClause, entity.SelectClauseComment);
        ApplyClause(queryBreakdown.FromClause, entity.FromClause, entity.FromClauseComment);
        ApplyClause(queryBreakdown.WhereClause, entity.WhereClause, entity.WhereClauseComment);
        ApplyClause(queryBreakdown.GroupByClause, entity.GroupByClause, entity.GroupByClauseComment);
        ApplyClause(queryBreakdown.HavingClause, entity.HavingClause, entity.HavingClauseComment);
        ApplyClause(queryBreakdown.OrderByClause, entity.OrderByClause, entity.OrderByClauseComment);
        ApplyClause(queryBreakdown.OffsetClause, entity.OffsetClause, entity.OffsetClauseComment);
        ApplyClause(queryBreakdown.FetchClause, entity.FetchClause, entity.FetchClauseComment);

        ApplyDialectClauses(queryBreakdown, entity.DialectClausesJson);

        if (!string.IsNullOrEmpty(entity.WithClause))
        {
            queryBreakdown.SetWithClauseValue(entity.WithClause);
        }

        if (!string.IsNullOrEmpty(entity.RawSql))
        {
            queryBreakdown.RawSql = entity.RawSql;
        }

        // Restore setup clauses
        if (!string.IsNullOrEmpty(entity.SetupClausesJson))
        {
            var setupClauses = DeserializeList(entity.SetupClausesJson);
            queryBreakdown.SetupClauses.Clear();
            foreach (var clause in setupClauses)
            {
                queryBreakdown.SetupClauses.Add(clause);
            }
        }

        // Restore finish clauses
        if (!string.IsNullOrEmpty(entity.FinishClausesJson))
        {
            var finishClauses = DeserializeArrayList(entity.FinishClausesJson);
            queryBreakdown.FinishClauses.Clear();
            foreach (var clause in finishClauses)
            {
                queryBreakdown.FinishClauses.Add(clause);
            }
        }

        // Restore parameters
        if (!string.IsNullOrEmpty(entity.ParametersJson))
        {
            var parameters = DeserializeDictionary(entity.ParametersJson);
            queryBreakdown.Parameters.Clear();
            foreach (var kvp in parameters)
            {
                queryBreakdown.Parameters[kvp.Key] = kvp.Value;
            }
        }

        return queryBreakdown;
    }

    /// <summary>
    /// Converts a QueryBreakdown to a QueryBreakdownEntity with related entities.
    /// </summary>
    public (QueryBreakdownEntity Entity, List<QueryParameterEntity> Parameters, List<WithClauseEntity> WithClauses) MapToEntityWithRelations(QueryBreakdown queryBreakdown)
    {
        ArgumentNullException.ThrowIfNull(queryBreakdown);

        var entity = MapToEntity(queryBreakdown);

        // Map parameters
        var parameterEntities = new List<QueryParameterEntity>();
        foreach (var param in queryBreakdown.ParameterList)
        {
            parameterEntities.Add(new QueryParameterEntity
            {
                ParameterName = param.Name,
                ParameterValue = param.Value?.ToString(),
                ParameterTypeName = param.Value?.GetType().FullName
            });
        }

        // Map the WITH clauses added in code. The parsed ones are in the entity's WithClause text.
        var withClauseEntities = new List<WithClauseEntity>();
        int orderIndex = 0;
        foreach (var withClause in queryBreakdown.AddedWithClauses)
        {
            withClauseEntities.Add(new WithClauseEntity
            {
                CteName = withClause.TableName,
                ColumnList = withClause.Clause,
                CteDefinition = withClause.Sql?.SelectClause?.Clause ?? string.Empty,
                OrderIndex = orderIndex++
            });
        }

        return (entity, parameterEntities, withClauseEntities);
    }

    /// <summary>
    /// Converts a QueryBreakdownEntity with related entities back to a QueryBreakdown.
    /// </summary>
    public QueryBreakdown MapToDomainModelWithRelations(QueryBreakdownEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        var queryBreakdown = MapToDomainModel(entity);

        // Reconstruct Parameters dictionary from parameter entities if they are loaded
        if (entity.Parameters != null && entity.Parameters.Count > 0)
        {
            queryBreakdown.Parameters.Clear();
            foreach (var paramEntity in entity.Parameters)
            {
                // Store with @ prefix to match how AddParameter works
                var key = paramEntity.ParameterName.StartsWith('@')
                    ? paramEntity.ParameterName
                    : $"@{paramEntity.ParameterName}";

#pragma warning disable CS8601 // Parameters is Dictionary<string, object> but SQL parameter values can legitimately be null; widening the public dict value type is a broad ripple, deferred.
                queryBreakdown.Parameters[key] = DeserializeParameterValue(paramEntity);
#pragma warning restore CS8601
            }
        }

        return queryBreakdown;
    }

    /// <summary>
    /// Applies a stored clause value and comment to a target clause, leaving it untouched when the value is empty.
    /// </summary>
    private static void ApplyClause(ISqlClause target, string? value, string? comment)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        target.Clause = value;
        target.Comment = comment;
    }

    /// <summary>
    /// Reconstructs a parameter value from its stored string and type name, falling back to the raw
    /// string when no type information is available or the conversion fails.
    /// </summary>
    private static object? DeserializeParameterValue(QueryParameterEntity paramEntity)
    {
        if (string.IsNullOrEmpty(paramEntity.ParameterTypeName) || string.IsNullOrEmpty(paramEntity.ParameterValue))
        {
            return paramEntity.ParameterValue;
        }

        var type = Type.GetType(paramEntity.ParameterTypeName);
        if (type == null)
        {
            return paramEntity.ParameterValue;
        }

        try
        {
            return Convert.ChangeType(paramEntity.ParameterValue, type);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            // If conversion fails, use string value
            return paramEntity.ParameterValue;
        }
    }

    /// <summary>
    /// The breakdown saved as <paramref name="typeName"/>, empty, in its own dialect (#239): SQL Server's when no type
    /// was saved, as for rows saved before it was kept.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The type isn't loaded, as when its SqlTools package isn't referenced, or isn't a <see cref="QueryBreakdown"/>.
    /// Reading it as SQL Server instead would change the query without saying so.
    /// </exception>
    internal static QueryBreakdown CreateBreakdown(string? typeName)
    {
        if (string.IsNullOrEmpty(typeName))
        {
            return new QueryBreakdown();
        }

        var type = Type.GetType(typeName, throwOnError: false);
        if (type is null || type.IsAbstract || !typeof(QueryBreakdown).IsAssignableFrom(type))
        {
            throw new InvalidOperationException(
                $"The query was saved as {typeName}, which isn't a query breakdown that's loaded here. Reference the SqlTools package for its dialect to read it back.");
        }

        return (QueryBreakdown)Activator.CreateInstance(type)!;
    }

    // The type's full name and assembly, without the version, so a newer package still reads it.
    private static string TypeName(Type type) => $"{type.FullName}, {type.Assembly.GetName().Name}";

    // The clauses with no column of their own: those a dialect adds to SQL Server's, which are public clause
    // properties declared below QueryBreakdown, and the other queries of a UNION, INTERSECT or EXCEPT, which every
    // dialect has (#219). They keep MariaDB's and BigQuery's name for it, so rows saved before #219 still load.
    private static IEnumerable<PropertyInfo> DialectClauseProperties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => (p.DeclaringType != typeof(QueryBreakdown) || p.Name == nameof(QueryBreakdown.SetOperationClause))
                && p.DeclaringType is not null
                && typeof(QueryBreakdown).IsAssignableFrom(p.DeclaringType)
                && typeof(ISqlClause).IsAssignableFrom(p.PropertyType)
                && p.CanRead
                && p.GetIndexParameters().Length == 0)
            .OrderBy(p => p.Name, StringComparer.Ordinal);

    internal static string? SerializeDialectClauses(QueryBreakdown queryBreakdown)
    {
        var clauses = new SortedDictionary<string, string?[]>(StringComparer.Ordinal);
        foreach (var property in DialectClauseProperties(queryBreakdown.GetType()))
        {
            if (property.GetValue(queryBreakdown) is ISqlClause clause && !string.IsNullOrEmpty(clause.Clause))
            {
                clauses[property.Name] = [clause.Clause, clause.Comment];
            }
        }

        return clauses.Count == 0 ? null : JsonSerializer.Serialize(clauses);
    }

    internal static void ApplyDialectClauses(QueryBreakdown queryBreakdown, string? json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return;
        }

        var saved = JsonSerializer.Deserialize<Dictionary<string, string?[]>>(json) ?? [];
        var properties = DialectClauseProperties(queryBreakdown.GetType()).ToDictionary(p => p.Name, StringComparer.Ordinal);
        foreach (var (name, values) in saved)
        {
            if (!properties.TryGetValue(name, out var property))
            {
                continue;
            }

            if (property.GetValue(queryBreakdown) is not ISqlClause clause)
            {
                if (!property.CanWrite || Activator.CreateInstance(property.PropertyType) is not ISqlClause created)
                {
                    continue;
                }

                property.SetValue(queryBreakdown, created);
                clause = created;
            }

            clause.Clause = values.Length > 0 ? values[0] ?? string.Empty : string.Empty;
            clause.Comment = values.Length > 1 ? values[1] : null;
        }
    }

    #region Helper Methods

    internal static string SerializeList(List<string> list)
    {
        return JsonSerializer.Serialize(list);
    }

    internal static List<string> DeserializeList(string json)
    {
        return JsonSerializer.Deserialize<List<string>>(json) ?? [];
    }

    internal static string SerializeArrayList(ArrayList list)
    {
        var stringList = new List<string>();
        foreach (var item in list)
        {
            stringList.Add(item?.ToString() ?? string.Empty);
        }
        return JsonSerializer.Serialize(stringList);
    }

    internal static ArrayList DeserializeArrayList(string json)
    {
        var stringList = JsonSerializer.Deserialize<List<string>>(json) ?? [];
        var arrayList = new ArrayList();
        foreach (var item in stringList)
        {
            arrayList.Add(item);
        }
        return arrayList;
    }

    internal static string SerializeDictionary(Dictionary<string, object> dict)
    {
        var stringDict = new Dictionary<string, string>();
        foreach (var kvp in dict)
        {
            stringDict[kvp.Key] = kvp.Value?.ToString() ?? string.Empty;
        }
        return JsonSerializer.Serialize(stringDict);
    }

    internal static Dictionary<string, object> DeserializeDictionary(string json)
    {
        var stringDict = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];
        var result = new Dictionary<string, object>();
        foreach (var kvp in stringDict)
        {
            result[kvp.Key] = kvp.Value;
        }
        return result;
    }

    #endregion
}

