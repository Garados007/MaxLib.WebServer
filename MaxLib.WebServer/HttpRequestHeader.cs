using System.Collections.ObjectModel;
using System;

#nullable enable

namespace MaxLib.WebServer
{
    [Serializable]
    public class HttpRequestHeader : HttpHeader
    {
        private static readonly char[] AcceptListSeparators = [',', ' '];

        protected override void ResetCache()
        {
            base.ResetCache();
            fieldAccept = null;
            fieldAcceptCharset = null;
            fieldAcceptEncoding = null;
            host = null;
            cookie = null;
        }

        public string Url
        {
            get => Location.Url;
            set => Location.SetLocation(value ?? "/");
        }

        public HttpLocation Location { get; } = new HttpLocation("/");

        private Lazy<string>? host;
        public string Host
        {
            get
            {
                if (host != null)
                    return host.Value;
                return (host = new Lazy<string>(
                    () => HeaderParameter.TryGetValue("Host", out string value) ?
                        value : ""
                )).Value;
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                SetResetLock(true);
                HeaderParameter["Host"] = value;
                host = new Lazy<string>(value);
                SetResetLock(false);
            }
        }

        public HttpPost Post { get; } = new HttpPost();

        private Lazy<ReadOnlyCollection<string>>? fieldAccept;
        public ReadOnlyCollection<string> FieldAccept
        {
            get
            {
                if (fieldAccept != null)
                    return fieldAccept.Value;
                return (fieldAccept = new Lazy<ReadOnlyCollection<string>>(
                    () => new ReadOnlyCollection<string>(
                        HeaderParameter.TryGetValue("Accept", out string value) ?
                            value.Split(
                                AcceptListSeparators,
                                StringSplitOptions.RemoveEmptyEntries
                            ) : []
                    )
                )).Value;
            }
            set
            {
                _ = value ?? throw new ArgumentNullException(nameof(value));
                var header = string.Join(", ", value);
                SetResetLock(true);
                HeaderParameter["Accept"] = header;
                fieldAccept = new Lazy<ReadOnlyCollection<string>>(value);
                SetResetLock(false);
            }
        }
        
        private Lazy<ReadOnlyCollection<string>>? fieldAcceptCharset;
        public ReadOnlyCollection<string> FieldAcceptCharset
        {
            get
            {
                if (fieldAcceptCharset != null)
                    return fieldAcceptCharset.Value;
                return (fieldAcceptCharset = new Lazy<ReadOnlyCollection<string>>(
                    () => new ReadOnlyCollection<string>(
                        HeaderParameter.TryGetValue("Accept-Charset", out string value) ?
                            value.Split(
                                AcceptListSeparators,
                                StringSplitOptions.RemoveEmptyEntries
                            ) : []
                    )
                )).Value;
            }
            set
            {
                _ = value ?? throw new ArgumentNullException(nameof(value));
                var header = string.Join(", ", value);
                SetResetLock(true);
                HeaderParameter["Accept-Charset"] = header;
                fieldAcceptCharset = new Lazy<ReadOnlyCollection<string>>(value);
                SetResetLock(false);
            }
        }

        private Lazy<ReadOnlyCollection<string>>? fieldAcceptEncoding;
        public ReadOnlyCollection<string> FieldAcceptEncoding
        {
            get
            {
                if (fieldAcceptEncoding != null)
                    return fieldAcceptEncoding.Value;
                return (fieldAcceptEncoding = new Lazy<ReadOnlyCollection<string>>(
                    () => new ReadOnlyCollection<string>(
                        HeaderParameter.TryGetValue("Accept-Encoding", out string value) ?
                            value.Split(
                                AcceptListSeparators,
                                StringSplitOptions.RemoveEmptyEntries
                            ) : []
                    )
                )).Value;
            }
            set
            {
                _ = value ?? throw new ArgumentNullException(nameof(value));
                var header = string.Join(", ", value);
                SetResetLock(true);
                HeaderParameter["Accept-Encoding"] = header;
                fieldAcceptEncoding = new Lazy<ReadOnlyCollection<string>>(value);
                SetResetLock(false);
            }
        }
        
        public HttpConnectionType FieldConnection
        {
            get
            {
                // RFC 9112 §9.3: close takes precedence over every other connection option.
                var keepAlive = false;
                if (HeaderParameter.TryGetValue("Connection", out string value))
                {
                    foreach (var token in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (string.Equals(token, "close", StringComparison.OrdinalIgnoreCase))
                            return HttpConnectionType.Close;
                        if (string.Equals(token, "keep-alive", StringComparison.OrdinalIgnoreCase))
                            keepAlive = true;
                    }
                }
                if (keepAlive)
                    return HttpConnectionType.KeepAlive;

                // The default depends on HttpProtocol as well as the header. Do not cache it:
                // changing HttpProtocol does not invalidate the header-parameter cache.
                if (!HttpProtocol.StartsWith("HTTP/", StringComparison.Ordinal))
                    return HttpConnectionType.Close;
                var version = HttpProtocol[5..];
                if (!version.Contains('.', StringComparison.Ordinal))
                    version += ".0";
                return Version.TryParse(version, out var parsed) &&
                    (parsed.Major > 1 || (parsed.Major == 1 && parsed.Minor >= 1))
                    ? HttpConnectionType.KeepAlive : HttpConnectionType.Close;
            }
            set
            {
                SetResetLock(true);
                switch (value)
                {
                    case HttpConnectionType.KeepAlive:
                        HeaderParameter["Connection"] = "keep-alive";
                        break;
                    case HttpConnectionType.Close:
                        HeaderParameter["Connection"] = "close";
                        break;
                    default:
                        SetResetLock(false);
                        throw new NotSupportedException($"Unsupported connection type {value}");
                }
                SetResetLock(false);
            }
        }
        
        private Lazy<HttpCookie>? cookie;
        public HttpCookie Cookie
        {
            get
            {
                if (cookie != null)
                    return cookie.Value;
                return (cookie = new Lazy<HttpCookie>(
                    () => HeaderParameter.TryGetValue("Cookie", out string value) ?
                        new HttpCookie(value) :
                        new HttpCookie("")
                )).Value;
            }
        }

        public string? FieldUserAgent
        {
            get => GetHeader("User-Agent");
            set 
            {
                SetResetLock(true);
                SetHeader("User-Agent", value);
                SetResetLock(false);
            }
        }
    }
}
