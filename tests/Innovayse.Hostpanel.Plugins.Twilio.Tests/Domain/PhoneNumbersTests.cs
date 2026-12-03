using Innovayse.Hostpanel.Plugins.Twilio.Domain;

namespace Innovayse.Hostpanel.Plugins.Twilio.Tests.Domain;

/// <summary>E.164 validation, masking and the list setting.</summary>
public sealed class PhoneNumbersTests
{
    /// <summary>Only a plus, a non-zero country digit and at most 15 digits in all is E.164.</summary>
    /// <param name="value">The text.</param>
    /// <param name="expected">Whether it is E.164.</param>
    [Theory]
    [InlineData("+15005550006", true)]
    [InlineData("+37491234567", true)]
    [InlineData("+123456789012345", true)]
    [InlineData("+1234567890123456", false)]
    [InlineData("15005550006", false)]
    [InlineData("+05005550006", false)]
    [InlineData("+1 500 555 0006", false)]
    [InlineData("+1500555000a", false)]
    [InlineData("+15005550006\n", false)]
    [InlineData("\n+15005550006", false)]
    [InlineData("+1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsE164_AcceptsOnlyE164(string? value, bool expected)
    {
        Assert.Equal(expected, PhoneNumbers.IsE164(value));
    }

    /// <summary>A mask keeps the plus, two leading and two trailing digits.</summary>
    [Fact]
    public void Mask_HidesTheMiddleDigits()
    {
        Assert.Equal("+15*******06", PhoneNumbers.Mask("+15005550006"));
    }

    /// <summary>A text that is not a number is never echoed by the mask.</summary>
    [Fact]
    public void Mask_NotANumber_IsAPlaceholder()
    {
        Assert.DoesNotContain("secret", PhoneNumbers.Mask("secret-text"), StringComparison.Ordinal);
    }

    /// <summary>A list is split on commas, semicolons and spaces, and a repeat is dropped.</summary>
    [Fact]
    public void TryParseList_SplitsAndDropsRepeats()
    {
        Assert.True(PhoneNumbers.TryParseList("+15005550001, +15005550002;+15005550001", out var numbers));
        Assert.Equal(new[] { "+15005550001", "+15005550002" }, numbers);
    }

    /// <summary>One bad entry makes the whole list invalid.</summary>
    [Fact]
    public void TryParseList_BadEntry_IsInvalid()
    {
        Assert.False(PhoneNumbers.TryParseList("+15005550001, 0991234567", out var numbers));
        Assert.Empty(numbers);
    }
}
