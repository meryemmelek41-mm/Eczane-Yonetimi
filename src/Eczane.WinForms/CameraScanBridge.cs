using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Eczane.WinForms;

/// <summary>
/// Masaüstü uygulamasından harici NuGet/OpenCV bağımlılığı olmadan canlı kamera (veya fotoğraf)
/// ile GS1 DataMatrix / QR / EAN-13 karekod okuyup sonucu doğrudan WinForms ekranına aktarır.
/// Yalnızca 127.0.0.1 üzerinde rastgele port ve tek oturumluk token ile çalışır.
/// </summary>
public sealed class CameraScanBridge : IDisposable
{
    private readonly HttpListener listener;
    private readonly string token;
    private readonly CancellationTokenSource cts = new();
    private readonly Action<string> onBarcodeReceived;
    private bool disposed;

    public string Url { get; }

    public CameraScanBridge(Action<string> onBarcodeReceived)
    {
        this.onBarcodeReceived = onBarcodeReceived;
        var port = GetFreePort();
        token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        Url = $"http://127.0.0.1:{port}/scan/{token}/";

        listener = new HttpListener();
        listener.Prefixes.Add(Url);
        listener.Start();

        _ = Task.Run(ListenLoopAsync);
    }

    public void OpenInBrowser() => Process.Start(new ProcessStartInfo(Url) { UseShellExecute = true });

    private async Task ListenLoopAsync()
    {
        while (!cts.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync();
            }
            catch (ObjectDisposedException) { break; }
            catch (HttpListenerException) { break; }

            _ = Task.Run(() => HandleRequestAsync(context));
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext context)
    {
        try
        {
            var req = context.Request;
            var res = context.Response;
            res.Headers.Add("Cache-Control", "no-store");

            if (req.HttpMethod == "GET")
            {
                var bytes = Encoding.UTF8.GetBytes(BuildHtmlPage());
                res.ContentType = "text/html; charset=utf-8";
                res.ContentLength64 = bytes.Length;
                await res.OutputStream.WriteAsync(bytes);
                res.Close();
                return;
            }

            if (req.HttpMethod == "POST" && req.Url?.AbsolutePath.EndsWith("/result", StringComparison.OrdinalIgnoreCase) == true)
            {
                using var reader = new StreamReader(req.InputStream, Encoding.UTF8);
                var code = (await reader.ReadToEndAsync()).Trim();
                if (!string.IsNullOrWhiteSpace(code))
                    onBarcodeReceived(code);

                var ok = Encoding.UTF8.GetBytes("OK");
                res.ContentType = "text/plain; charset=utf-8";
                res.ContentLength64 = ok.Length;
                await res.OutputStream.WriteAsync(ok);
                res.Close();
                return;
            }

            res.StatusCode = 404;
            res.Close();
        }
        catch { /* İstemci bağlantıyı kapattı */ }
    }

    private static int GetFreePort()
    {
        using var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        var port = ((IPEndPoint)tcp.LocalEndpoint).Port;
        tcp.Stop();
        return port;
    }

    private static string BuildHtmlPage() => """
        <!DOCTYPE html>
        <html lang="tr">
        <head>
        <meta charset="utf-8" />
        <meta name="viewport" content="width=device-width, initial-scale=1" />
        <title>Eczane Yönetimi — Kamera ile Karekod Oku</title>
        <style>
          body{margin:0;font-family:"Segoe UI",system-ui,sans-serif;background:#f2f6f3;color:#152f29;display:flex;justify-content:center;padding:24px}
          .card{background:#fff;border:1px solid #dbe7df;border-radius:12px;padding:20px;max-width:640px;width:100%;box-shadow:0 8px 28px rgba(16,46,38,.08)}
          h1{margin:0 0 6px;font-size:1.35rem;color:#102e26}
          p{margin:0 0 14px;color:#466157;font-size:.95rem}
          video{width:100%;border-radius:8px;background:#0f201b;display:block;min-height:260px}
          .row{display:flex;flex-wrap:wrap;gap:8px;margin-top:12px;align-items:center}
          button,label.btn{border:none;border-radius:8px;padding:10px 16px;font-size:.92rem;font-weight:600;cursor:pointer;background:#155a48;color:#fff}
          button.alt,label.btn.alt{background:#e3efe8;color:#102e26}
          .status{margin-top:12px;padding:10px 12px;border-radius:8px;background:#eef5ef;font-size:.92rem}
          .status.ok{background:#d7f3e4;color:#0e533d;font-weight:600}
          .status.err{background:#ffebe6;color:#7b2421;font-weight:600}
        </style>
        </head>
        <body>
        <div class="card">
          <h1>Kamera ile İlaç Karekodu Oku</h1>
          <p>İlaç kutusunun üzerindeki <strong>GS1 DataMatrix</strong> karekodunu kameraya yaklaştırın. Okunan kod otomatik olarak masaüstü uygulamasına aktarılır.</p>
          <video id="video" autoplay playsinline muted></video>
          <div class="row">
            <button id="startBtn">Kamerayı Başlat</button>
            <button id="stopBtn" class="alt">Durdur</button>
            <label class="btn alt">Fotoğraftan Oku<input id="fileInput" type="file" accept="image/*" style="display:none" /></label>
          </div>
          <div id="status" class="status">Kamera başlatılıyor…</div>
        </div>
        <script>
        const video = document.getElementById("video");
        const statusEl = document.getElementById("status");
        const fileInput = document.getElementById("fileInput");
        let stream = null, running = false, rafId = null, zxingControls = null, zxingLoaded = null;

        function setStatus(msg, cls = "") {
          statusEl.textContent = msg;
          statusEl.className = "status " + cls;
        }
        function loadZxing() {
          if (window.ZXingBrowser) return Promise.resolve();
          if (zxingLoaded) return zxingLoaded;
          zxingLoaded = new Promise((resolve, reject) => {
            const s = document.createElement("script");
            s.src = "https://cdn.jsdelivr.net/npm/@zxing/browser@0.1.5/umd/zxing-browser.min.js";
            s.async = true;
            s.onload = () => resolve();
            s.onerror = () => reject(new Error("ZXing okuyucu yüklenemedi. İnternet bağlantısını kontrol edin."));
            document.head.appendChild(s);
          });
          return zxingLoaded;
        }
        async function hasNativeDataMatrix() {
          if (!("BarcodeDetector" in window)) return false;
          try { return (await BarcodeDetector.getSupportedFormats()).includes("data_matrix"); } catch { return false; }
        }
        async function sendResult(code) {
          stopCamera();
          setStatus("Okundu! Masaüstü uygulamasına gönderiliyor: " + code, "ok");
          const resp = await fetch("result", { method: "POST", body: code });
          if (resp.ok) {
            setStatus("Başarılı! Karekod masaüstü uygulamasına aktarıldı. Bu sekmeyi kapatabilir veya yeni kutu okutabilirsiniz.", "ok");
          } else {
            setStatus("Masaüstü uygulamasına gönderilemedi.", "err");
          }
        }
        function stopCamera() {
          running = false;
          if (rafId !== null) { cancelAnimationFrame(rafId); rafId = null; }
          if (zxingControls && zxingControls.stop) { try { zxingControls.stop(); } catch {} zxingControls = null; }
          if (stream) { stream.getTracks().forEach(t => t.stop()); stream = null; }
        }
        async function startCamera() {
          stopCamera();
          if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            setStatus("Bu tarayıcı kamerayı desteklemiyor. Chrome veya Edge kullanın.", "err");
            return;
          }
          running = true;
          try {
            if (await hasNativeDataMatrix()) {
              stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: "environment" }, width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false });
              video.srcObject = stream;
              await video.play();
              const detector = new BarcodeDetector({ formats: ["data_matrix", "qr_code", "ean_13", "code_128"] });
              setStatus("Kamera aktif (Yerel DataMatrix). İlaç kutusunu sabit tutun…");
              const loop = async () => {
                if (!running) return;
                try {
                  const res = await detector.detect(video);
                  if (res && res.length > 0 && res[0].rawValue) { await sendResult(res[0].rawValue); return; }
                } catch {}
                rafId = requestAnimationFrame(loop);
              };
              rafId = requestAnimationFrame(loop);
              return;
            }
            setStatus("Karekod okuyucu motor yükleniyor…");
            await loadZxing();
            const reader = new window.ZXingBrowser.BrowserMultiFormatReader();
            setStatus("Kamera aktif (ZXing DataMatrix/QR). İlaç kutusunu sabit tutun…");
            zxingControls = await reader.decodeFromConstraints(
              { video: { facingMode: { ideal: "environment" } } },
              video,
              (result) => { if (running && result && result.getText()) sendResult(result.getText()); }
            );
          } catch (err) {
            stopCamera();
            setStatus(err && err.name === "NotAllowedError"
              ? "Kamera izni reddedildi. Tarayıcı adres çubuğundan izin verin."
              : (err && err.message ? err.message : "Kamera başlatılamadı."), "err");
          }
        }
        fileInput.addEventListener("change", async () => {
          if (!fileInput.files || !fileInput.files.length) return;
          const url = URL.createObjectURL(fileInput.files[0]);
          try {
            const img = new Image();
            img.src = url;
            await img.decode();
            if (await hasNativeDataMatrix()) {
              const found = await new BarcodeDetector({ formats: ["data_matrix", "qr_code", "ean_13", "code_128"] }).detect(img);
              if (found && found.length > 0 && found[0].rawValue) { await sendResult(found[0].rawValue); return; }
            }
            await loadZxing();
            const res = await new window.ZXingBrowser.BrowserMultiFormatReader().decodeFromImageElement(img);
            if (res && res.getText()) await sendResult(res.getText());
            else setStatus("Fotoğrafta karekod bulunamadı. Daha net ve aydınlık çekin.", "err");
          } catch {
            setStatus("Fotoğraftan karekod okunamadı.", "err");
          } finally {
            URL.revokeObjectURL(url);
            fileInput.value = "";
          }
        });
        document.getElementById("startBtn").addEventListener("click", startCamera);
        document.getElementById("stopBtn").addEventListener("click", () => { stopCamera(); setStatus("Kamera durduruldu."); });
        window.addEventListener("beforeunload", stopCamera);
        startCamera();
        </script>
        </body>
        </html>
        """;

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        cts.Cancel();
        try { listener.Stop(); } catch { }
        try { listener.Close(); } catch { }
        cts.Dispose();
    }
}
