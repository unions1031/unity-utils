// 앱에 넣은 웹 파일을 http://127.0.0.1:포트 로 내보내는 작은 정적 서버(등록한 경로만, GET·HEAD만)
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 오프라인 웹 UI를 웹뷰에 띄우기 위한 루프백 전용 정적 서버입니다.
    /// file:// 페이지는 출처가 없어 Bridge가 받지 않으므로, 이 서버의 <see cref="Origin"/>을 허용 출처로 씁니다.
    /// 파일 시스템을 읽지 않고 <see cref="Add(string, byte[], string)"/>로 등록한 경로만 내보냅니다.
    /// </summary>
    public sealed class LocalWebServer : IDisposable
    {
        private const int MaxHeadBytes = 8192;
        private const int HeadDeadlineMs = 5000; // 요청 머리 전체를 받는 데 쓰는 시간(조금씩 보내는 연결 차단)
        private const int MaxConnections = 32;

        private readonly ConcurrentDictionary<string, Entry> _files = new ConcurrentDictionary<string, Entry>(StringComparer.Ordinal);
        private readonly ConcurrentDictionary<TcpClient, byte> _clients = new ConcurrentDictionary<TcpClient, byte>();
        private TcpListener _listener;

        /// <summary>서버 포트입니다. <see cref="Start"/> 전에는 0입니다.</summary>
        public int Port { get; private set; }

        /// <summary>Bridge 허용 출처로 쓸 주소(<c>http://127.0.0.1:포트</c>)입니다.</summary>
        public string Origin => "http://127.0.0.1:" + Port;

        public bool IsRunning => _listener != null;

        /// <summary>경로에 해당하는 전체 주소입니다.</summary>
        public string UrlFor(string path) => Origin + NormalizePath(path);

        /// <summary>파일을 등록합니다. 내용 형식을 비우면 확장자로 정합니다. 시작한 뒤에도 등록할 수 있습니다.</summary>
        /// <param name="path">"/"로 시작하는 경로(예: /index.html). "/"는 /index.html을 내보냅니다.</param>
        public void Add(string path, byte[] body, string contentType = null)
        {
            if (body == null)
                throw new ArgumentNullException(nameof(body));
            path = NormalizePath(path);
            _files[path] = new Entry(body, contentType ?? GuessType(path));
        }

        /// <summary>글 파일을 UTF-8로 등록합니다.</summary>
        public void Add(string path, string text, string contentType = null) =>
            Add(path, Encoding.UTF8.GetBytes(text ?? throw new ArgumentNullException(nameof(text))), contentType);

        /// <summary>127.0.0.1에서 듣기 시작합니다. 포트를 0으로 두면 빈 포트를 고릅니다.</summary>
        public void Start(int port = 0)
        {
            if (_listener != null)
                throw new InvalidOperationException("서버가 이미 시작되었습니다.");
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            _listener = listener;
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Task.Run(() => AcceptLoop(listener));
        }

        public void Stop()
        {
            var listener = _listener;
            _listener = null;
            listener?.Stop();
            foreach (var client in _clients.Keys)
                client.Close();
        }

        public void Dispose() => Stop();

        private async Task AcceptLoop(TcpListener listener)
        {
            while (true)
            {
                TcpClient client;
                try { client = await listener.AcceptTcpClientAsync(); }
                catch (Exception) { return; } // Stop()으로 닫힘
                if (_clients.Count >= MaxConnections || !_clients.TryAdd(client, 0))
                {
                    client.Close();
                    continue;
                }
                _ = Task.Run(() => Serve(client));
            }
        }

        private void Serve(TcpClient client)
        {
            try
            {
                var stream = client.GetStream();
                var head = ReadHead(client, stream);
                Respond(stream, head);
            }
            catch (Exception)
            {
                // 연결이 끊기거나 시간이 지나면 그냥 닫습니다.
            }
            finally
            {
                _clients.TryRemove(client, out _);
                client.Close();
            }
        }

        private void Respond(Stream stream, string head)
        {
            if (head == null)
            {
                Write(stream, 400, null, false);
                return;
            }
            var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
            var parts = lines[0].Split(' ');
            if (parts.Length != 3 || !parts[1].StartsWith("/", StringComparison.Ordinal) || !HostIsLoopback(lines))
            {
                Write(stream, 400, null, false);
                return;
            }
            var method = parts[0];
            if (method != "GET" && method != "HEAD")
            {
                Write(stream, 405, null, false);
                return;
            }
            var path = parts[1];
            var cut = path.IndexOfAny(new[] { '?', '#' });
            if (cut >= 0)
                path = path.Substring(0, cut);
            path = Uri.UnescapeDataString(path); // 브라우저가 인코딩한 공백·한글 경로
            if (path == "/")
                path = "/index.html";
            _files.TryGetValue(path, out var entry);
            Write(stream, entry == null ? 404 : 200, entry, method == "HEAD");
        }

        private bool HostIsLoopback(string[] lines)
        {
            foreach (var line in lines)
            {
                if (!line.StartsWith("Host:", StringComparison.OrdinalIgnoreCase))
                    continue;
                var host = line.Substring(5).Trim();
                return host == "127.0.0.1:" + Port || host == "localhost:" + Port;
            }
            return false;
        }

        private static string ReadHead(TcpClient client, Stream stream)
        {
            var buffer = new byte[MaxHeadBytes];
            var length = 0;
            var deadline = Environment.TickCount + HeadDeadlineMs;
            while (length < buffer.Length)
            {
                var left = deadline - Environment.TickCount;
                if (left <= 0)
                    return null;
                client.ReceiveTimeout = left;
                var read = stream.Read(buffer, length, buffer.Length - length);
                if (read <= 0)
                    return null;
                length += read;
                var text = Encoding.ASCII.GetString(buffer, 0, length);
                var end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (end >= 0)
                    return text.Substring(0, end);
            }
            return null;
        }

        private static void Write(Stream stream, int status, Entry entry, bool headOnly)
        {
            var body = entry?.Body ?? Encoding.UTF8.GetBytes(Reason(status));
            var type = entry?.ContentType ?? "text/plain; charset=utf-8";
            var head = "HTTP/1.1 " + status + " " + Reason(status) + "\r\n" +
                       "Content-Type: " + type + "\r\n" +
                       "Content-Length: " + body.Length + "\r\n" +
                       "Cache-Control: no-store\r\n" +
                       "X-Content-Type-Options: nosniff\r\n" +
                       "Connection: close\r\n\r\n";
            var headBytes = Encoding.ASCII.GetBytes(head);
            stream.Write(headBytes, 0, headBytes.Length);
            if (!headOnly)
                stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        private static string Reason(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                default: return "Bad Request";
            }
        }

        private static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path[0] != '/')
                throw new ArgumentException("경로는 /로 시작해야 합니다.", nameof(path));
            foreach (var segment in path.Split('/'))
            {
                if (segment == "." || segment == "..")
                    throw new ArgumentException("경로에 . 이나 .. 를 쓸 수 없습니다.", nameof(path));
            }
            return path == "/" ? "/index.html" : path;
        }

        private static string GuessType(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".html":
                case ".htm": return "text/html; charset=utf-8";
                case ".js": return "text/javascript; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".webp": return "image/webp";
                case ".txt": return "text/plain; charset=utf-8";
                default: return "application/octet-stream";
            }
        }

        private sealed class Entry
        {
            public Entry(byte[] body, string contentType)
            {
                Body = body;
                ContentType = contentType;
            }

            public byte[] Body { get; }
            public string ContentType { get; }
        }
    }
}
