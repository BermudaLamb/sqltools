using System.Runtime.CompilerServices;
using RulesEngine.Interfaces;
using RulesEngine.Models;
using SqlTools.Rules.Rule;

[assembly: InternalsVisibleTo("SqlTools.Rules.Tests", AllInternalsVisible = true)]

namespace SqlTools.Rules;

/// <summary>
/// Engine for executing rule sets by translating them to the Microsoft RulesEngine format.
/// </summary>
internal class RuleSetEngine
{
    private readonly IRulesEngine _innerRulesEngine;
    private readonly RuleTranslator _translator;

    /// <summary>
    /// Initializes a new instance of the <see cref="RuleSetEngine"/> class with default dependencies.
    /// </summary>
    public RuleSetEngine() : this(new RulesEngine.RulesEngine(), new RuleTranslator())
    {

    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RuleSetEngine"/> class with specified dependencies.
    /// </summary>
    /// <param name="innerRulesEngine">The underlying rules engine to use for execution.</param>
    /// <param name="translator">The translator to convert rule sets to workflow format.</param>
    internal RuleSetEngine(IRulesEngine innerRulesEngine, RuleTranslator translator)
    {
        _innerRulesEngine = innerRulesEngine;
        _translator = translator;
    }

    /// <summary>
    /// Executes all rules in the rule set against the provided input.
    /// </summary>
    /// <param name="ruleSet">The rule set to execute.</param>
    /// <param name="input">The input object to evaluate against the rules.</param>
    /// <returns>A task representing the asynchronous operation, containing true if all rules passed, false otherwise.</returns>
    public async ValueTask<bool> RunRules(RuleSet ruleSet, object input)
    {
        var name = ruleSet.RuleSetId.ToString();

        if (!_innerRulesEngine.ContainsWorkflow(name))
        {
            var workflow = _translator.TranslateRuleSet(ruleSet);
            workflow.WorkflowName = name;
            _innerRulesEngine.AddOrUpdateWorkflow(workflow);
        }

        var result = await _innerRulesEngine.ExecuteAllRulesAsync(name, new RuleParameter("input", input));

        var success = result?.TrueForAll(tree => tree.IsSuccess) ?? false;

        return success;
    }
}

/// <summary>
/// Translates rule expressions from the rules Domain-Specific-Language to Microsoft.RulesEngine format.
/// </summary>
internal class RuleTranslator
{
    private readonly IVisitor<string> _localRuleVisitor;

    /// <summary>
    /// Initializes a new instance of the <see cref="RuleTranslator"/> class with a default local rule visitor.
    /// </summary>
    public RuleTranslator() : this(new LocalVisitor())
    {

    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RuleTranslator"/> class with a specified rule visitor.
    /// </summary>
    /// <param name="localRuleVisitor">The rule visitor to use for translating expressions to strings.</param>
    public RuleTranslator(IVisitor<string> localRuleVisitor)
    {
        _localRuleVisitor = localRuleVisitor;
    }

    /// <summary>
    /// Translates a rule set to a Microsoft RulesEngine workflow.
    /// </summary>
    /// <param name="ruleSet">The rule set to translate.</param>
    /// <returns>A workflow containing the translated rules.</returns>
    public Workflow TranslateRuleSet(RuleSet ruleSet)
    {
        var workflowRules = new List<RulesEngine.Models.Rule>();

        var ruleSetRule = TranslateRule(ruleSet);
        workflowRules.Add(ruleSetRule);

        return new Workflow
        {
            RuleExpressionType = RulesEngine.Models.RuleExpressionType.LambdaExpression,
            Rules = workflowRules
        };
    }

    /// <summary>
    /// Translates a single rule to a Microsoft RulesEngine rule.
    /// </summary>
    /// <param name="rule">The rule to translate.</param>
    /// <returns>A Microsoft RulesEngine rule with the expression converted to a string.</returns>
    public RulesEngine.Models.Rule TranslateRule(IRule rule)
    {
        var expressionString = rule.Expression.Accept(_localRuleVisitor);
        return new RulesEngine.Models.Rule
        {
            RuleName = "R1",
            Expression = expressionString
        };
    }
}
