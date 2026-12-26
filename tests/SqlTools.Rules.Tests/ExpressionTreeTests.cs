using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using SqlTools.SqlBreakdown.Expressions;
using LinqExpression = System.Linq.Expressions.Expression;

namespace SqlTools.Rules.Tests;

/// <summary>
/// The LINQ expression trees the rules are built from: arithmetic, string matching, a dictionary's indexer and a value
/// read from the encounter data in Data.json.
/// </summary>
public class ExpressionTreeTests
{
    private static readonly Guid _pesDataTableGUID = new Guid("41639c8f-fecf-4449-b6e6-53f796c0c3e4");
    private const string EncounterIDKey = "DimPatientEnEncounterID";
    private const long FirstEncounterID = 5000000;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        Converters =
        {
            new HierarchicalDataConverter(),
            new FlatDataConverter(),
            new ObjectToInferredTypesConverter()
        }
    };

    public Dictionary<long, IHierarchicalData>? _encounterLookup;

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        // Data.json is the fixture: the test that reads it fails if the encounter isn't there.
        var allData = JsonSerializer.Deserialize<List<IHierarchicalData>>(File.ReadAllText(@"Data.json"), _jsonOptions) ?? [];

        var rootDatas = allData.Where(x => x.DataSourceGuid == _pesDataTableGUID).ToList();

        foreach (var rootData in rootDatas)
        {
            var encounterID = (long)rootData.Data[EncounterIDKey];
            var childData = allData.Where(x => (long)x.Data[EncounterIDKey] == encounterID && x.DataSourceGuid != rootData.DataSourceGuid);
            rootData.AllChildData = childData;
        }

        _encounterLookup = rootDatas.ToDictionary(x => (long)x.Data[EncounterIDKey]);
    }

    [Test]
    public void DictionaryIndexer_CompiledLambda_ReadsTheKeysValue()
    {
        var dictionary = new Dictionary<string, object>
        {
            ["key1"] = "value1",
            ["RowID"] = 123,
        };

        var dictionaryParam = LinqExpression.Parameter(typeof(Dictionary<string, object>));

        var indexProperty = GetIndexProperty(dictionary.GetType());

        var indexerExpr = LinqExpression.MakeIndex(dictionaryParam, indexProperty, new[] { LinqExpression.Constant("key1") });

        var lambda = LinqExpression.Lambda<Func<Dictionary<string, object>, object>>(indexerExpr, dictionaryParam).Compile();

        var result = lambda(dictionary);

        Assert.That(result, Is.EqualTo("value1"));
    }

    [Test]
    public void InputProperty_CompiledLambda_ReadsTheEncountersValue()
    {
        Assert.That(_encounterLookup, Does.ContainKey(FirstEncounterID), "Data.json should hold the first encounter");
        IHierarchicalData encounter = _encounterLookup![FirstEncounterID];

        var inputProperty = new InputPropertyExpression(_pesDataTableGUID, "DischargeDateTime");

        var func = GetDataExpression(inputProperty);
        LambdaExpression lambda = func;
        var compiledLambda = lambda.Compile();
        var result = compiledLambda.DynamicInvoke(encounter);

        Assert.That(result, Is.EqualTo(new DateTime(2015, 1, 3, 0, 0, 0, DateTimeKind.Unspecified)));
    }

    private static Expression<Func<IHierarchicalData, object>> GetDataExpression(InputPropertyExpression Property)
    {
        if (Property.SecondaryDataSource == null)
        {
            Expression<Func<IHierarchicalData, object>> func = hd => hd.Data[Property.DataKeyLookup];
            return func;
        }

        throw new InvalidOperationException("should not happen");
    }

    private static PropertyInfo GetIndexProperty(Type type)
    {
        return type.GetProperties().First(x => x.GetIndexParameters().Length > 0);
    }

    [Test]
    public void Arithmetic_CompiledLambda_ComparesTheSum()
    {
        // Addition is an add expression for "1 + 2"
        var one = LinqExpression.Constant(1, typeof(int));
        var two = LinqExpression.Constant(2, typeof(int));
        var addition = LinqExpression.Add(one, two);

        var fifty = LinqExpression.Constant(50, typeof(int));
        var lessThan = LinqExpression.LessThanOrEqual(addition, fifty);

        var expr = lessThan;

        // Print out the expression.
        var exprString = expr.ToString();
        TestContext.Out.WriteLine(exprString);

        var lambda = LinqExpression.Lambda<Func<bool>>(expr).Compile();

        var result = lambda();
        Assert.That(result, Is.True);
    }

    [TestCase("01", ExpectedResult = true)]
    [TestCase("012C", ExpectedResult = true)]
    [TestCase("012c", ExpectedResult = true)]
    [TestCase("oasd", ExpectedResult = false)]
    public bool StartsWith_CompiledLambda_IgnoresCase(string value)
    {
        var foobaz = new Foobaz
        {
            Properties =
            {
                { "FirstName", "Bob" }
            }
        };

        var param = LinqExpression.Parameter(typeof(Foobaz), "input");
        var memberExpression = LinqExpression.Property(param, "DepartmentCode");

        var startsWithCall = StartsWith(memberExpression, value);

        Expression<Func<Foobaz, bool>> lambda = LinqExpression.Lambda<Func<Foobaz, bool>>(startsWithCall, param);

        TestContext.Out.WriteLine(lambda.ToString());

        var result = lambda.Compile()(foobaz);

        return result;
    }

    static MethodCallExpression StartsWith(System.Linq.Expressions.Expression expression, string value)
    {
        return StartsWith(expression, LinqExpression.Constant(value));
    }

    static MethodCallExpression StartsWith(System.Linq.Expressions.Expression expression, System.Linq.Expressions.Expression valueExpression)
    {
        var startWithMethodInfo = typeof(string).GetMethod("StartsWith", new Type[] { typeof(string), typeof(StringComparison) })!;
        //"".StartsWith("", StringComparison.OrdinalIgnoreCase)
        var call = LinqExpression.Call(expression, startWithMethodInfo, valueExpression, LinqExpression.Constant(StringComparison.OrdinalIgnoreCase));

        return call;
    }
}

public abstract class FoobarBase
{
    public abstract string DepartmentCode { get; }
}

public class Foobaz : FoobarBase
{
    public Foobaz()
    {
        DepartmentId = 250000;
    }

    public override string DepartmentCode => "012C3";

    public long DepartmentId { get; }

    public IDictionary<string, object> Properties { get; } = new Dictionary<string, object>();
}
