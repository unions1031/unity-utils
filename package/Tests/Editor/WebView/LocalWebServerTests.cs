// 앱에 넣은 웹 파일을 루프백으로 내보내는 LocalWebServer의 응답·거절 규칙을 검증합니다.
using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class LocalWebServerTests
    {
        private LocalWebServer _server;

        [SetUp]
        public void StartServer()
        {
            _server = new LocalWebServer();
            _server.Add("/index.html", "<p>안녕</p>");
            _server.Add("/data/info.json", "{\"a\":1}");
            _server.Add("/app.bin", new byte[] { 1, 2, 3 }, "application/x-test");
            _server.Start();
        }

        [TearDown]
        public void StopServer() => _server.Dispose();

        [Test]
        public void OriginIsLoopbackWithAssignedPort()
        {
            Assert.That(_server.Port, Is.GreaterThan(0));
            Assert.That(_server.Origin, Is.EqualTo("http://127.0.0.1:" + _server.Port));
            Assert.That(_server.UrlFor("/index.html"), Is.EqualTo(_server.Origin + "/index.html"));
        }

        [Test]
        public void ServesRegisteredFileWithTypeAndLength()
        {
            var r = Send("GET /index.html HTTP/1.1");
            Assert.That(r.Status, Is.EqualTo(200));
            Assert.That(r.Head, Does.Contain("Content-Type: text/html; charset=utf-8"));
            Assert.That(r.Head, Does.Contain("Content-Length: " + Encoding.UTF8.GetByteCount("<p>안녕</p>")));
            Assert.That(r.Body, Is.EqualTo("<p>안녕</p>"));
        }

        [Test]
        public void RootServesIndexAndQueryIsIgnored()
        {
            Assert.That(Send("GET / HTTP/1.1").Body, Is.EqualTo("<p>안녕</p>"));
            var json = Send("GET /data/info.json?x=1#y HTTP/1.1");
            Assert.That(json.Status, Is.EqualTo(200));
            Assert.That(json.Head, Does.Contain("Content-Type: application/json; charset=utf-8"));
            Assert.That(json.Body, Is.EqualTo("{\"a\":1}"));
        }

        [Test]
        public void ExplicitContentTypeIsKept()
        {
            var r = Send("GET /app.bin HTTP/1.1");
            Assert.That(r.Head, Does.Contain("Content-Type: application/x-test"));
            Assert.That(r.Head, Does.Contain("Content-Length: 3"));
        }

        [Test]
        public void HeadSendsHeadersWithoutBody()
        {
            var r = Send("HEAD /index.html HTTP/1.1");
            Assert.That(r.Status, Is.EqualTo(200));
            Assert.That(r.Body, Is.Empty);
        }

        [TestCase("GET /missing.html HTTP/1.1", 404)]
        [TestCase("GET /../index.html HTTP/1.1", 404)]
        [TestCase("GET /data/../index.html HTTP/1.1", 404)]
        [TestCase("POST /index.html HTTP/1.1", 405)]
        [TestCase("GET index.html HTTP/1.1", 400)]
        [TestCase("garbage", 400)]
        public void RejectsUnknownPathsMethodsAndBadRequests(string requestLine, int status)
        {
            Assert.That(Send(requestLine).Status, Is.EqualTo(status));
        }

        [Test]
        public void RejectsForeignHostHeader()
        {
            // DNS 재바인딩으로 다른 사이트가 이 서버를 읽지 못하게 Host가 루프백일 때만 답합니다.
            Assert.That(Send("GET /index.html HTTP/1.1", "evil.example.com").Status, Is.EqualTo(400));
            Assert.That(Send("GET /index.html HTTP/1.1", "localhost:" + _server.Port).Status, Is.EqualTo(200));
        }

        [Test]
        public void FileAddedAfterStartIsServed()
        {
            _server.Add("/late.txt", "late");
            var r = Send("GET /late.txt HTTP/1.1");
            Assert.That(r.Head, Does.Contain("Content-Type: text/plain; charset=utf-8"));
            Assert.That(r.Body, Is.EqualTo("late"));
        }

        [Test]
        public void PercentEncodedPathMatchesRegisteredPath()
        {
            // 브라우저는 공백·한글 경로를 퍼센트 인코딩해 요청합니다.
            _server.Add("/폴더/한 글.html", "ok");
            var r = Send("GET /%ED%8F%B4%EB%8D%94/%ED%95%9C%20%EA%B8%80.html HTTP/1.1");
            Assert.That(r.Status, Is.EqualTo(200));
            Assert.That(r.Body, Is.EqualTo("ok"));
        }

        [Test]
        public void StopClosesConnectionsStillSendingHeaders()
        {
            using (var client = new TcpClient())
            {
                client.Connect("127.0.0.1", _server.Port);
                client.ReceiveTimeout = 3000;
                var stream = client.GetStream();
                var partial = Encoding.ASCII.GetBytes("GET /index.html HTTP/1.1\r\n");
                stream.Write(partial, 0, partial.Length);
                System.Threading.Thread.Sleep(200); // 서버가 연결을 받아 읽기 시작할 시간
                _server.Dispose();
                var buffer = new byte[16];
                int read;
                try { read = stream.Read(buffer, 0, buffer.Length); }
                catch (IOException e) when (!(e.InnerException is SocketException s && s.SocketErrorCode == SocketError.TimedOut))
                {
                    read = 0; // 연결 재설정으로 와도 닫힌 것. 시간 초과는 열려 있다는 뜻이라 그대로 실패합니다.
                }
                Assert.That(read, Is.Zero, "Stop 뒤에도 연결이 열려 있습니다.");
            }
        }

        [Test]
        public void AddRejectsPathWithoutLeadingSlash()
        {
            Assert.Catch<ArgumentException>(() => _server.Add("index.html", "x"));
            Assert.Catch<ArgumentException>(() => _server.Add("/a/../b", "x"));
        }

        [Test]
        public void StopReleasesPort()
        {
            var port = _server.Port;
            _server.Dispose();
            Assert.Catch<SocketException>(() =>
            {
                using (var client = new TcpClient())
                    client.Connect("127.0.0.1", port);
            });
        }

        private struct Reply
        {
            public int Status;
            public string Head;
            public string Body;
        }

        private Reply Send(string requestLine, string host = null)
        {
            using (var client = new TcpClient())
            {
                client.Connect("127.0.0.1", _server.Port);
                client.ReceiveTimeout = 5000;
                var stream = client.GetStream();
                var request = requestLine + "\r\nHost: " + (host ?? "127.0.0.1:" + _server.Port) + "\r\nConnection: close\r\n\r\n";
                var bytes = Encoding.ASCII.GetBytes(request);
                stream.Write(bytes, 0, bytes.Length);
                var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                var text = Encoding.UTF8.GetString(buffer.ToArray());
                var split = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                Assert.That(split, Is.GreaterThan(0), "응답 머리가 없습니다: " + text);
                var head = text.Substring(0, split);
                var status = int.Parse(head.Split(' ')[1]);
                return new Reply { Status = status, Head = head, Body = text.Substring(split + 4) };
            }
        }
    }
}
