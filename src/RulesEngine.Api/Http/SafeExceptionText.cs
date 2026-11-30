using System.Text;

namespace RulesEngine.Api.Http;

/// <summary>
/// Describes an exception without any message. A message can quote request data, which must never be logged.
/// </summary>
internal static class SafeExceptionText
{
    public static string Describe(Exception exception)
    {
        var text = new StringBuilder();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (text.Length > 0)
            {
                text.AppendLine().Append("caused by ");
            }

            text.Append(current.GetType().FullName).AppendLine().Append(current.StackTrace);
        }

        return text.ToString();
    }
}
