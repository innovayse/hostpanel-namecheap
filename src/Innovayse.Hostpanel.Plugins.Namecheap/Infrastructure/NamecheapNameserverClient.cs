using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Namecheap.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Namecheap.Domain;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Wire;
using Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure.Xml;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Namecheap.Infrastructure;

/// <summary>The child nameserver commands of the Namecheap XML API behind <see cref="INamecheapNameserverApi"/>.</summary>
internal sealed class NamecheapNameserverClient : INamecheapNameserverApi
{
    /// <summary>Runs the commands.</summary>
    private readonly NamecheapCommandRunner _runner;

    /// <summary>Initializes a new instance of the <see cref="NamecheapNameserverClient"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="logger">Logger for the outcome of each call.</param>
    public NamecheapNameserverClient(IPanelTransport transport, ILogger logger)
    {
        _runner = new NamecheapCommandRunner(new NamecheapRequestSender(transport), new NamecheapAnswers(logger));
    }

    /// <inheritdoc/>
    public Task<NamecheapReply<NamecheapChildNameserver>> GetAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string hostName,
        CancellationToken ct)
    {
        return _runner.QueryAsync(
            connection,
            NamecheapCommands.NsGetInfo,
            NamecheapForms.ChildNameserver(domain, hostName),
            response => NamecheapNameserverReader.ReadInfo(response, hostName, NamecheapCommands.NsGetInfo),
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> CreateAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string hostName,
        string address,
        CancellationToken ct)
    {
        return _runner.ChangeAsync(
            connection,
            NamecheapCommands.NsCreate,
            NamecheapForms.ChildNameserverCreate(domain, hostName, address),
            NamecheapResults.NsCreate,
            NamecheapResults.Success,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> UpdateAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string hostName,
        string oldAddress,
        string address,
        CancellationToken ct)
    {
        return _runner.ChangeAsync(
            connection,
            NamecheapCommands.NsUpdate,
            NamecheapForms.ChildNameserverUpdate(domain, hostName, oldAddress, address),
            NamecheapResults.NsUpdate,
            NamecheapResults.Success,
            ct);
    }

    /// <inheritdoc/>
    public Task<NamecheapReply> DeleteAsync(
        NamecheapConnection connection,
        NamecheapDomainName domain,
        string hostName,
        CancellationToken ct)
    {
        return _runner.ChangeAsync(
            connection,
            NamecheapCommands.NsDelete,
            NamecheapForms.ChildNameserver(domain, hostName),
            NamecheapResults.NsDelete,
            NamecheapResults.Success,
            ct);
    }
}
