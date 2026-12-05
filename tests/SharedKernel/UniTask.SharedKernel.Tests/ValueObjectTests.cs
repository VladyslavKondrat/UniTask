using UniTask.SharedKernel;

namespace UniTask.SharedKernel.Tests;

public sealed class ValueObjectTests
{
    [Fact]
    public void Check_Currency_LowercaseCode_ShouldNormalizeToUppercase()
    {
        var currency = new Currency("pln");

        Assert.Equal("PLN", currency.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("PL")]
    [InlineData("PLN1")]
    public void Check_Currency_InvalidCode_ShouldThrow(string code)
    {
        Assert.Throws<ArgumentException>(() => new Currency(code));
    }

    [Fact]
    public void Check_Money_NegativeAmount_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(-0.01m));
    }

    [Fact]
    public void Check_Money_EqualAmountAndCurrency_ShouldCompareByValue()
    {
        var first = new Money(12m, new Currency("PLN"));
        var second = new Money(12m, new Currency("pln"));

        Assert.Equal(first, second);
    }

    [Fact]
    public void Check_Description_Whitespace_ShouldThrow()
    {
        Assert.Throws<ArgumentException>(() => new Description("   "));
    }

    [Fact]
    public void Check_Description_ValidText_ShouldTrimWhitespace()
    {
        var description = new Description("  Help needed  ");

        Assert.Equal("Help needed", description.Value);
    }
}
