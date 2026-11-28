namespace RuleStudio.Api.Tests.RuleSets;

/// <summary>A body whose length the client cannot declare.</summary>
internal sealed class UnknownLengthStream(byte[] content) : MemoryStream(content)
{
    public override bool CanSeek => false;
}
