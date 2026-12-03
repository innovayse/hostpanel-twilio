using Innovayse.Hostpanel.Plugins.Twilio.Domain;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Domain;

/// <summary>Rendering a message from a template.</summary>
public sealed class MessageRenderingTests
{
    /// <summary>Every token is replaced.</summary>
    [Fact]
    public void Render_ReplacesEveryToken()
    {
        var text = MessageTemplate.Render("{text} #{number} -> {link}", MessageTemplate.DefaultOperator, "New ticket", "T-7", "https://x.example/t/7");

        Assert.Equal("New ticket #T-7 -> https://x.example/t/7", text);
    }

    /// <summary>A blank template falls back to the default.</summary>
    [Fact]
    public void Render_BlankTemplate_UsesTheFallback()
    {
        Assert.Equal("New order O-1", MessageTemplate.Render(" ", MessageTemplate.DefaultClient, "New order O-1", "O-1", null));
    }

    /// <summary>The default staff template is the text and the link; without a link only the text is left, trimmed.</summary>
    [Fact]
    public void Render_DefaultStaffTemplate_OmitsAMissingLink()
    {
        Assert.Equal("Paid https://x.example/i/1", MessageTemplate.Render(null, MessageTemplate.DefaultOperator, "Paid", null, "https://x.example/i/1"));
        Assert.Equal("Paid", MessageTemplate.Render(null, MessageTemplate.DefaultOperator, "Paid", null, null));
    }

    /// <summary>A value that holds a token is never replaced a second time, so a record number cannot pull in the link.</summary>
    [Fact]
    public void Render_ValueHoldingAToken_IsNotReplacedAgain()
    {
        var text = MessageTemplate.Render("{number} {text}", MessageTemplate.DefaultOperator, "see {link}", "{link}", "https://x.example/secret");

        Assert.Equal("{link} see {link}", text);
    }

    /// <summary>A template that renders to nothing sends the text instead of an empty message.</summary>
    [Fact]
    public void Render_TemplateWithOnlyEmptyTokens_FallsBackToTheText()
    {
        Assert.Equal("Paid", MessageTemplate.Render("{number}", MessageTemplate.DefaultOperator, "Paid", null, null));
    }

    /// <summary>The token {event} of the first draft is no longer a token and stays as written.</summary>
    [Fact]
    public void Render_UnknownToken_StaysAsWritten()
    {
        Assert.Equal("{event} Paid", MessageTemplate.Render("{event} {text}", MessageTemplate.DefaultOperator, "Paid", null, null));
    }
}
