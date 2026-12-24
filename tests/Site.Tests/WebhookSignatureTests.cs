using System.Security.Cryptography;
using System.Text;
using Shouldly;
using Site.Webhooks;

namespace Site.Tests;

public class WebhookSignatureTests
{
    private static readonly string Hex = new('a', 64);

    [Fact]
    public void Reads_the_time_and_every_signature()
    {
        var header = WebhookSignature.Parse($"t=1700000000,v1={Hex},v1={new string('B', 64)}").ShouldNotBeNull();

        header.Timestamp.ShouldBe("1700000000");
        header.Signatures.Select(Convert.ToHexStringLower).ShouldBe([Hex, new string('b', 64)]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("t=1700000000")]
    [InlineData("v1={hex}")]
    [InlineData("t=1700000000,v1=abc")]
    [InlineData("t=1700000000,t=1700000000,v1={hex}")]
    [InlineData("t=-1,v1={hex}")]
    [InlineData("t=1700000000000,v1={hex}")]
    [InlineData("t=1700000000\n,v1={hex}")]
    [InlineData("t=1700000000,v1={hex}\n")]
    [InlineData("t=1700000000, v1={hex}")]
    [InlineData("t=1700000000,v0={hex}")]
    [InlineData("t=1700000000,v1={hex},")]
    [InlineData("t=1,v1={hex},v1={hex},v1={hex},v1={hex},v1={hex},v1={hex},v1={hex},v1={hex}")]
    public void Refuses_any_other_shape(string? header) =>
        WebhookSignature.Parse(header?.Replace("{hex}", Hex, StringComparison.Ordinal)).ShouldBeNull();

    [Theory]
    [InlineData(-301, false)]
    [InlineData(-300, true)]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void Is_fresh_for_five_minutes_either_way(int seconds, bool fresh) =>
        WebhookSignature.IsFresh(new WebhookSignatureHeader("1700000000", []), 1700000000 + seconds).ShouldBe(fresh);

    [Fact]
    public void Matches_when_one_signature_is_of_the_secret_the_time_and_the_body()
    {
        var body = "{}"u8.ToArray();
        var signature = HMACSHA256.HashData("secret"u8, Encoding.UTF8.GetBytes("1700000000.{}"));
        var header = new WebhookSignatureHeader("1700000000", [new byte[32], signature]);

        WebhookSignature.Matches(header, body, "secret").ShouldBeTrue();
        WebhookSignature.Matches(header, body, "another").ShouldBeFalse();
        WebhookSignature.Matches(header, "{ }"u8, "secret").ShouldBeFalse();
        WebhookSignature.Matches(header with { Timestamp = "1700000001" }, body, "secret").ShouldBeFalse();
    }
}
