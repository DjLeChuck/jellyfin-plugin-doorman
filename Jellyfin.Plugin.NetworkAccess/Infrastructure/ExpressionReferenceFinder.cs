using System.Linq.Expressions;
using System.Reflection;

namespace Jellyfin.Plugin.NetworkAccess.Infrastructure;

internal sealed class ExpressionReferenceFinder : ExpressionVisitor
{
    private readonly object _target;
    private bool _found;

    private ExpressionReferenceFinder(object target)
    {
        _target = target;
    }

    public static bool References(Expression expression, object target)
    {
        var finder = new ExpressionReferenceFinder(target);
        finder.Visit(expression);
        return finder._found;
    }

    public override Expression? Visit(Expression? node) => _found ? node : base.Visit(node);

    protected override Expression VisitConstant(ConstantExpression node)
    {
        if (ReferenceEquals(node.Value, _target))
        {
            _found = true;
        }

        return node;
    }

    // A lambda captures the array in a closure object, so the reference sits behind a field access.
    protected override Expression VisitMember(MemberExpression node)
    {
        if (node.Expression is ConstantExpression { Value: { } closure }
            && node.Member is FieldInfo field
            && ReferenceEquals(field.GetValue(closure), _target))
        {
            _found = true;
            return node;
        }

        return base.VisitMember(node);
    }
}
