using System.Text.Json;
using RulesEngine.Application.Definitions;

namespace RulesEngine.Application.Ports.Driven;

/// <summary>Reads an expression as written, reporting every format problem.</summary>
public interface IExpressionReader
{
    /// <summary>Reads <paramref name="expression"/>; error locations start with <paramref name="location"/>.</summary>
    ExpressionRead Read(JsonElement expression, string location);
}
