using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The key, the authorization code, the contact and Namecheap's own sentences never reach a log line, an exception
/// message
/// or a result, whether a call succeeds, is refused or fails.
/// </summary>
public sealed class NamecheapSecretHandlingTests
{
    /// <summary>The values that must never appear in anything the plugin writes or returns.</summary>
    private static readonly string[] Secrets =
    [
        NamecheapSamples.ApiKey,
        NamecheapSamples.EppCode,
        NamecheapSamples.ContactEmail,
        NamecheapSamples.ContactFirstName,
        FakeNamecheapServer.ErrorSentence,
        "secret-customer.example",
    ];

    /// <summary>The values that must not appear in the address of a request.</summary>
    private static readonly string[] AddressSecrets =
    [
        NamecheapSamples.ApiKey,
        NamecheapSamples.EppCode,
        NamecheapSamples.ContactEmail,
        NamecheapSamples.ApiUser,
    ];

    /// <summary>Refusals and answers of every kind leave no secret in the log or in a result.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RefusalsAndSuccesses_LeaveNoSecretInTheLogOrTheResults()
    {
        var harness = new NamecheapHarness();
        harness.Server.TakenElsewhere.Add("taken.com");
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        harness.Server.FailWith(NamecheapCommands.SetContacts, "2015182");
        harness.Server.FailWith(NamecheapCommands.TransferCreate, "2528166");
        var results = new List<object>
        {
            await harness.Plugin.RegisterAsync(
                new RegistrarRegisterContext(
                    NamecheapSamples.Connection(),
                    "taken.com",
                    1,
                    true,
                    false,
                    [],
                    NamecheapSamples.Contact()), CancellationToken.None),
            await harness.Plugin.RegisterAsync(
                new RegistrarRegisterContext(
                    NamecheapSamples.Connection(),
                    "fresh.com",
                    1,
                    true,
                    false,
                    [],
                    NamecheapSamples.Contact()), CancellationToken.None),
            await harness.Plugin.TransferAsync(
                new RegistrarTransferContext(
                    NamecheapSamples.Connection(),
                    "moved.com",
                    NamecheapSamples.EppCode,
                    false,
                    NamecheapSamples.Contact()), CancellationToken.None),
            await harness.Plugin.SetContactAsync(
                new RegistrarContactContext(
                    NamecheapSamples.Connection(),
                    NamecheapSamples.Domain(),
                    NamecheapSamples.Contact()), CancellationToken.None),
            await harness.Plugin.GetContactAsync(NamecheapSamples.DomainContext(), CancellationToken.None),
            await harness.Plugin.TestConnectionAsync(
                new RegistrarTestConnectionContext(
                    NamecheapSamples.Connection("wrong-invented-key", null, false)), CancellationToken.None),
        };

        foreach (var result in results)
        {
            RegistrarContract.AssertHidesSecrets(result, Secrets);
        }

        harness.LoggedText.Should().NotBeEmpty("the refusals are logged by number");
        foreach (var secret in Secrets)
        {
            harness.LoggedText.Should().NotContain(secret);
        }
    }

    /// <summary>
    /// An exception thrown for an unknown outcome carries a fixed phrase: no key, no code, no contact and no sentence.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ExceptionsAndTheirLog_LeaveNoSecret()
    {
        var harness = new NamecheapHarness();
        harness.Server.RawReply = "<oops " + FakeNamecheapServer.ErrorSentence;

        var act = () => harness.Plugin.TransferAsync(
            new RegistrarTransferContext(
                NamecheapSamples.Connection(),
                "moved.com",
                NamecheapSamples.EppCode,
                false,
                NamecheapSamples.Contact()), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<Exception>()).Which;
        foreach (var secret in Secrets)
        {
            thrown.ToString().Should().NotContain(secret);
            harness.LoggedText.Should().NotContain(secret);
        }
    }

    /// <summary>Nothing the plugin sends puts a secret in the address, whatever the command.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NoCommand_PutsASecretInTheAddress()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).PrivacyId = "9001";
        await harness.Plugin.RegisterAsync(
            new RegistrarRegisterContext(
                NamecheapSamples.Connection(),
                "fresh.com",
                1,
                true,
                false,
                [],
                NamecheapSamples.Contact()), CancellationToken.None);
        await harness.Plugin.TransferAsync(
            new RegistrarTransferContext(
                NamecheapSamples.Connection(),
                "moved.com",
                NamecheapSamples.EppCode,
                false,
                NamecheapSamples.Contact()), CancellationToken.None);
        await harness.Plugin.SetContactAsync(
            new RegistrarContactContext(
                NamecheapSamples.Connection(),
                NamecheapSamples.Domain(),
                NamecheapSamples.Contact()), CancellationToken.None);
        await harness.Plugin.SetWhoisPrivacyAsync(NamecheapSamples.Flag(true), CancellationToken.None);

        harness.Server.Requests.Should().NotBeEmpty();
        foreach (var request in harness.Server.Requests)
        {
            foreach (var secret in AddressSecrets)
            {
                request.Url.Should().NotContain(secret);
            }
        }
    }
}
