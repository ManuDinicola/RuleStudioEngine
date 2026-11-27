using System.Text.Json;

namespace RulesEngine.Application;

/// <summary>Reads an expression as written, reporting every format problem.</summary>
public interface IExpressionReader
{
    /// <summary>Reads <paramref name="expression"/>; error locations start with <paramref name="location"/>.</summary>
    ExpressionRead Read(JsonElement expression, string location);
}
