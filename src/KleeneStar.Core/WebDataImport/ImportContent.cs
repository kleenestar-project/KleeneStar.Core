using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// Reads the text a file based source imports: a file of the workspace's import directory
    /// or the answer of an http address.
    /// </summary>
    public static class ImportContent
    {
        /// <summary>
        /// Returns the settings naming where the content comes from, for a file based source.
        /// </summary>
        /// <returns>The settings.</returns>
        public static ImportSetting[] Settings()
        {
            return
            [
                new ImportSetting { Key = "location", Label = "kleenestar.core:import.setting.location", Help = "kleenestar.core:import.setting.location.help", Required = true }
            ];
        }

        /// <summary>
        /// Reads the text of the <c>location</c> setting.
        /// </summary>
        /// <param name="context">The context of the read.</param>
        /// <returns>The text.</returns>
        /// <exception cref="ImportException">It cannot be read.</exception>
        public static string Read(ImportSourceContext context)
        {
            var location = context.Value("location") ?? throw new ImportException("location");

            var bytes = location.Contains("://", StringComparison.Ordinal)
                ? Download(location, context)
                : ReadFile(location, context);

            using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

            return reader.ReadToEnd();
        }

        /// <summary>
        /// Resolves a file name below the import directory of the workspace.
        /// </summary>
        /// <param name="directory">The directory.</param>
        /// <param name="name">The name as entered.</param>
        /// <returns>The full path.</returns>
        /// <exception cref="ImportException">The name leaves the directory.</exception>
        public static string Resolve(string directory, string name)
        {
            var root = Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
            var path = Path.GetFullPath(Path.Combine(root, name));

            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                throw new ImportException("outside", name);
            }

            return path;
        }

        /// <summary>
        /// Reads a file of the import directory. A link leading out of it is refused.
        /// </summary>
        private static byte[] ReadFile(string name, ImportSourceContext context)
        {
            var file = new FileInfo(Resolve(context.Directory, name));

            if (!file.Exists)
            {
                throw new ImportException("nofile", name);
            }

            if (file.LinkTarget is not null)
            {
                throw new ImportException("outside", name);
            }

            if (file.Length > Limit(context))
            {
                throw new ImportException("toolarge");
            }

            return File.ReadAllBytes(file.FullName);
        }

        /// <summary>
        /// Fetches an address. The address every connection goes to is checked where it is
        /// opened, so neither a redirect nor a name resolving elsewhere gets around the rule.
        /// </summary>
        private static byte[] Download(string location, ImportSourceContext context)
        {
            if (!Uri.TryCreate(location, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ImportException("address", location);
            }

            var allowLocal = context.Options.AllowLocalAddresses;

            using var handler = new SocketsHttpHandler
            {
                UseProxy = false,
                MaxAutomaticRedirections = 3,
                ConnectCallback = async (connection, token) =>
                {
                    var addresses = await Dns.GetHostAddressesAsync(connection.DnsEndPoint.Host, token);

                    foreach (var address in addresses)
                    {
                        if (!allowLocal && IsLocal(address))
                        {
                            throw new ImportException("local", connection.DnsEndPoint.Host);
                        }
                    }

                    var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };

                    try
                    {
                        await socket.ConnectAsync(addresses, connection.DnsEndPoint.Port, token);

                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch
                    {
                        socket.Dispose();

                        throw;
                    }
                }
            };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = Limit(context) };

            try
            {
                return client.GetByteArrayAsync(uri, context.Cancellation).GetAwaiter().GetResult();
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                // the handler wraps what the connect callback refused
                if (ex.InnerException is ImportException refused)
                {
                    throw refused;
                }

                throw new ImportException("unreachable", location, ex.Message);
            }
        }

        /// <summary>
        /// Checks whether an address is the host itself or link-local (where cloud hosts answer
        /// with their own credentials).
        /// </summary>
        /// <param name="address">The address.</param>
        /// <returns>True when it is.</returns>
        public static bool IsLocal(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            if (IPAddress.IsLoopback(address) || address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any) || address.IsIPv6LinkLocal)
            {
                return true;
            }

            var bytes = address.GetAddressBytes();

            return address.AddressFamily == AddressFamily.InterNetwork && bytes[0] == 169 && bytes[1] == 254;
        }

        private static long Limit(ImportSourceContext context)
        {
            return Math.Max(1, context.Options.MaxSizeMegabytes) * 1024L * 1024L;
        }
    }
}
