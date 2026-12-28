using System.Runtime.CompilerServices;

// These types moved to the core SqlTools.QueryBreakdown package (#327). The forwards keep code compiled against an
// earlier SqlTools.SqlServer resolving them there.
[assembly: TypeForwardedTo(typeof(SqlTools.SqlBreakdown.Utilities.QueryCollectionAnalysisHelper))]
[assembly: TypeForwardedTo(typeof(SqlTools.SqlBreakdown.Classes.QuerySummary))]
[assembly: TypeForwardedTo(typeof(SqlTools.SqlBreakdown.Interfaces.QueryEngine.IQueryBreakdownCollectionView))]
[assembly: TypeForwardedTo(typeof(SqlTools.SqlBreakdown.Classes.ParameterUsageRecord))]
