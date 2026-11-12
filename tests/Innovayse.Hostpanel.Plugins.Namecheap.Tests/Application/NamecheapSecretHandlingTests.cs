using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Tests.Application;

/// <summary>
/// The key, the authorization code, the contact and Namecheap's own sentences never reach a log line, an exception
/// message or a result, whether a call succeeds, is refused or fails.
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

    /// <summary>Builds the order of a registration of a name.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The context.</returns>
    private static RegistrarRegisterContext Registration(string name)
    {
        return new RegistrarRegisterContext(
            NamecheapSamples.Connection(),
            name,
            1,
            true,
            false,
            [],
            NamecheapSamples.Contact());
    }

    /// <summary>Builds the order of a transfer in of a name.</summary>
    /// <returns>The context.</returns>
    private static RegistrarTransferContext Transfer()
    {
        return new RegistrarTransferContext(
            NamecheapSamples.Connection(),
            "moved.com",
            NamecheapSamples.EppCode,
            false,
            NamecheapSamples.Contact());
    }

    /// <summary>Builds the change of the contact of the sample domain.</summary>
    /// <returns>The context.</returns>
    private static RegistrarContactContext ContactChange()
    {
        return new RegistrarContactContext(
            NamecheapSamples.Connection(),
            NamecheapSamples.Domain(),
            NamecheapSamples.Contact());
    }

    /// <summary>Refusals and answers of every kind leave no secret in the log or in a result.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RefusalsAndSuccesses_LeaveNoSecretInTheLogOrTheResults()
    {
        var harness = new NamecheapHarness();
        harness.Server.TakenElsewhere.Add("taken.com");
        harness.Server.AddDomain(NamecheapSamples.DomainName);
        harness.Server.FailWith(NamecheapCommands.SetContacts, "2015182");
        harness.Server.FailWith(NamecheapCommands.TransferCreate, "2030280");
        var wrongKey = new RegistrarTestConnectionContext(
            NamecheapSamples.Connection("wrong-invented-key", null, false));
        var results = new List<object>
        {
            await harness.Plugin.RegisterAsync(Registration("taken.com"), CancellationToken.None),
            await harness.Plugin.RegisterAsync(Registration("fresh.com"), CancellationToken.None),
            await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None),
            await harness.Plugin.SetContactAsync(ContactChange(), CancellationToken.None),
            await harness.Plugin.GetContactAsync(NamecheapSamples.DomainContext(), CancellationToken.None),
            await harness.Plugin.TestConnectionAsync(wrongKey, CancellationToken.None),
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

        var act = () => harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<Exception>()).Which;
        foreach (var secret in Secrets)
        {
            thrown.ToString().Should().NotContain(secret);
            harness.LoggedText.Should().NotContain(secret);
        }
    }

    /// <summary>
    /// The error number that is not a listed refusal ends in an exception whose text and log line carry no secret and
    /// not Namecheap's sentence either.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task UnlistedErrorNumber_LeavesNoSecret()
    {
        var harness = new NamecheapHarness();
        harness.Server.FailWith(NamecheapCommands.Create, "5050900");

        var act = () => harness.Plugin.RegisterAsync(Registration("fresh.com"), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<Exception>()).Which;
        foreach (var secret in Secrets)
        {
            thrown.ToString().Should().NotContain(secret);
            harness.LoggedText.Should().NotContain(secret);
        }
    }

    /// <summary>
    /// Nothing the plugin sends puts a secret in the address, whatever the command, and every command carries the key
    /// in its body, so a change that moved it to the query string would fail here either way.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NoCommand_PutsASecretInTheAddress_AndEveryCommandCarriesTheKeyInTheBody()
    {
        var harness = new NamecheapHarness();
        harness.Server.AddDomain(NamecheapSamples.DomainName).PrivacyId = "9001";
        await harness.Plugin.RegisterAsync(Registration("fresh.com"), CancellationToken.None);
        await harness.Plugin.TransferAsync(Transfer(), CancellationToken.None);
        await harness.Plugin.SetContactAsync(ContactChange(), CancellationToken.None);
        await harness.Plugin.SetWhoisPrivacyAsync(NamecheapSamples.Flag(true), CancellationToken.None);

        harness.Server.Requests.Should().NotBeEmpty();
        foreach (var request in harness.Server.Requests)
        {
            request.Form[NamecheapFields.ApiKey].Should().Be(NamecheapSamples.ApiKey);
            foreach (var secret in AddressSecrets)
            {
                request.Url.Should().NotContain(secret);
            }
        }
    }
}
