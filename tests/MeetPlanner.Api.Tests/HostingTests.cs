using System.Net;
using System.Net.Http.Json;
using MeetPlanner.Api.Features;
using Microsoft.AspNetCore.Hosting;

namespace MeetPlanner.Api.Tests;

public sealed class HostingTests : ApiTest
{
    [Fact]
    public async Task Health_check_needs_no_account_and_pages_carry_security_headers()
    {
        var response = await App.CreateClient().GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Theory]
    [InlineData("203.0.113.9", "203.0.113.9", true)]
    [InlineData("::ffff:203.0.113.9", "203.0.113.9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    [InlineData("203.0.113.9", "203.0.113.10", false)]
    public void Groups_addresses_for_rate_limits(string first, string second, bool same) =>
        Assert.Equal(same, Accounts.ClientKey(IPAddress.Parse(first)) == Accounts.ClientKey(IPAddress.Parse(second)));

    [Theory]
    [InlineData("Test-Client-IP", HttpStatusCode.BadRequest)]
    [InlineData("", HttpStatusCode.TooManyRequests)]
    public async Task Uses_the_visitor_address_only_from_the_configured_header(string configured, HttpStatusCode expected)
    {
        await using var app = App.WithWebHostBuilder(host => host.UseSetting("ClientIpHeader", configured));
        var http = app.CreateClient();
        HttpStatusCode last = default;
        for (var i = 0; i < 21; i++)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/account/login")
            {
                Content = JsonContent.Create(new { email = $"guess{i}@example.com", password = "wrong password" }),
                Headers = { { "Test-Client-IP", $"203.0.113.{i}" } },
            };
            last = (await http.SendAsync(request)).StatusCode;
        }
        Assert.Equal(expected, last);
    }
}
