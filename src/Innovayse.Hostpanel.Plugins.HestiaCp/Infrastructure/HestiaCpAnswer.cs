using System.Net;

namespace Innovayse.Hostpanel.Plugins.HestiaCp.Infrastructure;

/// <summary>What the server answered to one request.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The body text; it is read, never logged or put in an exception.</param>
internal sealed record HestiaCpAnswer(HttpStatusCode Status, string Body);
