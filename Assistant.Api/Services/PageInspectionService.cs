using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using AngleSharp.Html.Parser;

using Assistant.Api.Options;

using Microsoft.Extensions.Options;

namespace Assistant.Api.Services;

/// <summary>Fetches and extracts bounded text from public web pages.</summary>
public sealed partial class PageInspectionService(
    HttpClient httpClient,
    IOptions<WebResearchOptions> options)
{
    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]

    private static partial Regex Whitespace { get; }

    private readonly WebResearchOptions _options = options.Value;

    /// <summary>Reads a public HTTP(S) page and returns bounded text and truncation metadata as JSON.</summary>
    /// <param name="address">The absolute URL to inspect.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<string> InspectAsync(
        string address,
        CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(address, UriKind.Absolute, out var currentUri)
            || !IsAllowedWebUri(currentUri))
        {
            throw new ArgumentException(
                "Only absolute public HTTP or HTTPS URLs on ports 80 or 443 can be inspected.",
                nameof(address));
        }

        for (var redirectCount = 0; ; redirectCount++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, currentUri);
            request.Headers.UserAgent.ParseAdd("WhatsAppAssistant/1.0");
            request.Headers.Accept.ParseAdd("text/html, application/xhtml+xml, text/plain");

            using var response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (IsRedirect(response.StatusCode) && response.Headers.Location is { } location)
            {
                if (redirectCount >= _options.MaxRedirects)
                {
                    throw new InvalidOperationException("The page exceeded the redirect limit.");
                }

                var redirectUri = location.IsAbsoluteUri
                    ? location
                    : new Uri(currentUri, location);

                if (!IsAllowedWebUri(redirectUri))
                {
                    throw new InvalidOperationException(
                        "The page redirected to a URL that is not allowed.");
                }

                currentUri = redirectUri;
                continue;
            }

            response.EnsureSuccessStatusCode();

            var mediaType = response.Content.Headers.ContentType?.MediaType;
            if (mediaType is not ("text/html" or "application/xhtml+xml" or "text/plain"))
            {
                throw new InvalidOperationException(
                    "The page response is not HTML or plain text.");
            }

            var boundedContent = await ReadBoundedAsync(
                response.Content,
                _options.MaxPageBytes,
                cancellationToken);
            var source = Encoding.UTF8.GetString(boundedContent.Content);

            var title = string.Empty;
            string text;
            if (mediaType == "text/plain")
            {
                text = source;
            }
            else
            {
                var document = new HtmlParser().ParseDocument(source);
                title = document.Title;
                foreach (var element in document.QuerySelectorAll(
                             "script, style, noscript, svg, nav, footer, header, form, iframe")
                         .ToArray())
                {
                    element.Remove();
                }

                text = document.Body?.TextContent ?? document.DocumentElement?.TextContent ?? "";
            }

            text = Whitespace.Replace(text, " ").Trim();
            var textTruncated = false;
            if (text.Length > _options.MaxPageCharacters)
            {
                text = text[.._options.MaxPageCharacters];
                textTruncated = true;
            }

            return JsonSerializer.Serialize(new
            {
                url = currentUri.AbsoluteUri,
                title = Whitespace.Replace(title ?? string.Empty, " ").Trim(),
                content = text,
                truncated = boundedContent.Truncated || textTruncated
            });
        }
    }

    private static bool IsRedirect(HttpStatusCode statusCode)
        => statusCode is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Redirect
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;

    private static bool IsAllowedWebUri(Uri uri)
        => (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && string.IsNullOrWhiteSpace(uri.UserInfo)
            && uri.IsDefaultPort
            && !uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            && !uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase);

    private static async Task<BoundedContent> ReadBoundedAsync(
        HttpContent content,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        await using var input = await content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        var buffer = new byte[81920];
        var truncated = content.Headers.ContentLength > maximumBytes;

        while (output.Length < maximumBytes)
        {
            var remainingBytes = maximumBytes - (int)output.Length;
            var bytesRead = await input.ReadAsync(
                buffer.AsMemory(0, Math.Min(buffer.Length, remainingBytes)),
                cancellationToken);
            if (bytesRead == 0)
            {
                break;
            }

            await output.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
        }

        if (!truncated && output.Length == maximumBytes)
        {
            var probe = new byte[1];
            truncated = await input.ReadAsync(probe.AsMemory(), cancellationToken) > 0;
        }

        return new BoundedContent(output.ToArray(), truncated);
    }

    private sealed record BoundedContent(byte[] Content, bool Truncated);

    internal static async ValueTask<Stream> ConnectToPublicAddressAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host, out var address)
            ? [address]
            : await Dns.GetHostAddressesAsync(host, cancellationToken);

        if (addresses.Length == 0 || addresses.Any(candidate => !IsPublicAddress(candidate)))
        {
            throw new HttpRequestException("The URL resolved to a non-public IP address.");
        }

        SocketException? lastSocketException = null;
        foreach (var candidate in addresses)
        {
            var socket = new Socket(
                candidate.AddressFamily,
                SocketType.Stream,
                ProtocolType.Tcp);

            try
            {
                await socket.ConnectAsync(
                    new IPEndPoint(candidate, context.DnsEndPoint.Port),
                    cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (SocketException exception)
            {
                lastSocketException = exception;
                socket.Dispose();
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        throw new HttpRequestException(
            "Could not connect to the public web host.",
            lastSocketException);
    }

    private static bool IsPublicAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var first = bytes[0];
            var second = bytes[1];
            var third = bytes[2];

            return first is not (0 or 10 or 127)
                && first < 224
                && !(first == 100 && second is >= 64 and <= 127)
                && !(first == 169 && second == 254)
                && !(first == 172 && second is >= 16 and <= 31)
                && !(first == 192 && second == 168)
                && !(first == 192 && second == 0)
                && !(first == 192 && second == 88 && third == 99)
                && !(first == 198 && second is 18 or 19)
                && !(first == 198 && second == 51 && third == 100)
                && !(first == 203 && second == 0 && third == 113);
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6
            || IPAddress.IsLoopback(address)
            || address.Equals(IPAddress.IPv6Any)
            || address.IsIPv6LinkLocal
            || address.IsIPv6Multicast)
        {
            return false;
        }

        return (bytes[0] & 0xE0) == 0x20
            && (bytes[0] & 0xFE) != 0xFC
            && !(bytes[0] == 0x20 && bytes[1] == 0x01 && bytes[2] <= 0x01)
            && !(bytes[0] == 0x20 && bytes[1] == 0x01
                && bytes[2] == 0x0D && bytes[3] == 0xB8)
            && !(bytes[0] == 0x20 && bytes[1] == 0x02)
            && !(bytes[0] == 0x3F && bytes[1] == 0xFF && (bytes[2] & 0xF0) == 0);
    }
}
