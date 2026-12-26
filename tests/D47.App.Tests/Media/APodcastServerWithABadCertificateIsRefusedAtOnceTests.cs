using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using D47.App.Media;
using Xunit;

namespace D47.App.Tests.Media;

/// <summary>The podcast client refuses a real TLS server whose certificate is not valid, after one connection and with no request sent.</summary>
[Trait("Category", "Integration")]
public class APodcastServerWithABadCertificateIsRefusedAtOnceTests
{
    [Fact]
    public async Task ASelfSignedServerIsConnectedToOnceAndNeverAsked()
    {
        var token = TestContext.Current.CancellationToken;
        using var certificate = SelfSigned();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var enclosure = new Uri($"https://localhost:{((IPEndPoint)listener.LocalEndpoint).Port}/episode.mp3");
        var connections = 0;
        var asked = 0;

        var serving = Task.Run(
            async () =>
            {
                while (true)
                {
                    TcpClient client;

                    try
                    {
                        client = await listener.AcceptTcpClientAsync(token);
                    }
                    catch (Exception ex) when (ex is SocketException or InvalidOperationException or OperationCanceledException)
                    {
                        return;
                    }

                    connections++;

                    using (client)
                    {
                        try
                        {
                            await using var tls = new SslStream(client.GetStream());
                            await tls.AuthenticateAsServerAsync(certificate);
                            asked += await tls.ReadAsync(new byte[1], token);
                        }
                        catch (Exception ex) when (ex is IOException or AuthenticationException)
                        {
                        }
                    }
                }
            },
            token);

        using var http = HttpRangeStream.CreateClient();
        var failure = await Task.Run(() => Assert.ThrowsAny<IOException>(() => HttpRangeStream.Open(http, enclosure)), token);

        listener.Stop();
        await serving;

        Assert.Equal(HttpRangeStream.BadCertificate, failure.Message);
        Assert.Equal(1, connections);
        Assert.Equal(0, asked);
    }

    private static X509Certificate2 SelfSigned()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=wrong.example", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        // Windows TLS cannot serve with the in-memory key the request leaves on the certificate.
        return X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pfx), null);
    }
}
