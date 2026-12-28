// Canlı kamera ve fotoğraf üzerinden GS1 DataMatrix / QR / EAN-13 karekod okuyucu
window.eczaneScanner = (() => {
    let stream = null;
    let running = false;
    let rafId = null;
    let zxingControls = null;
    let zxingLoaded = null;

    function loadZxing() {
        if (window.ZXingBrowser) return Promise.resolve();
        if (zxingLoaded) return zxingLoaded;
        zxingLoaded = new Promise((resolve, reject) => {
            const script = document.createElement("script");
            script.src = "https://cdn.jsdelivr.net/npm/@zxing/browser@0.1.5/umd/zxing-browser.min.js";
            script.async = true;
            script.onload = () => resolve();
            script.onerror = () => reject(new Error("Alternatif karekod motoru (@zxing/browser) yüklenemedi. İnternet bağlantısını kontrol edin."));
            document.head.appendChild(script);
        });
        return zxingLoaded;
    }

    async function hasNativeDataMatrix() {
        if (!("BarcodeDetector" in window)) return false;
        try {
            const formats = await BarcodeDetector.getSupportedFormats();
            return formats.includes("data_matrix");
        } catch {
            return false;
        }
    }

    function report(dotnetRef, method, payload) {
        if (dotnetRef) dotnetRef.invokeMethodAsync(method, payload);
    }

    async function start(videoId, dotnetRef) {
        stop();
        const video = document.getElementById(videoId);
        if (!video) return;

        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            report(dotnetRef, "OnCameraError", "Bu tarayıcı kamera erişimini desteklemiyor. Chrome/Edge (localhost veya HTTPS) kullanın.");
            return;
        }

        running = true;
        try {
            if (await hasNativeDataMatrix()) {
                stream = await navigator.mediaDevices.getUserMedia({
                    video: { facingMode: { ideal: "environment" }, width: { ideal: 1280 }, height: { ideal: 720 } },
                    audio: false
                });
                video.srcObject = stream;
                await video.play();
                const detector = new BarcodeDetector({ formats: ["data_matrix", "qr_code", "ean_13", "code_128"] });
                const loop = async () => {
                    if (!running) return;
                    try {
                        const results = await detector.detect(video);
                        if (results && results.length > 0 && results[0].rawValue) {
                            const val = results[0].rawValue;
                            stop();
                            report(dotnetRef, "OnBarcodeScanned", val);
                            return;
                        }
                    } catch { /* Kare henüz hazır değil */ }
                    rafId = requestAnimationFrame(loop);
                };
                report(dotnetRef, "OnCameraStatus", "Canlı kamera hazır (Yerel DataMatrix okuyucu). İlaç kutusundaki karekodu kameraya yaklaştırın.");
                rafId = requestAnimationFrame(loop);
                return;
            }

            // Yerel BarcodeDetector DataMatrix desteklemiyorsa @zxing/browser fallback (Safari, Firefox, vb.)
            report(dotnetRef, "OnCameraStatus", "Karekod motoru yükleniyor...");
            await loadZxing();
            const reader = new window.ZXingBrowser.BrowserMultiFormatReader();
            report(dotnetRef, "OnCameraStatus", "Canlı kamera hazır (ZXing DataMatrix/QR okuyucu). İlaç kutusundaki karekodu kameraya tutun.");
            zxingControls = await reader.decodeFromConstraints(
                { video: { facingMode: { ideal: "environment" } } },
                video,
                (result, _err) => {
                    if (!running) return;
                    if (result && result.getText()) {
                        const val = result.getText();
                        stop();
                        report(dotnetRef, "OnBarcodeScanned", val);
                    }
                }
            );
        } catch (err) {
            stop();
            const msg = err && err.name === "NotAllowedError"
                ? "Kamera izni reddedildi. Tarayıcı adres çubuğundan kamera izni verin."
                : (err && err.message ? err.message : "Kamera başlatılamadı.");
            report(dotnetRef, "OnCameraError", msg);
        }
    }

    async function scanFile(inputId, dotnetRef) {
        const input = document.getElementById(inputId);
        if (!input || !input.files || input.files.length === 0) return;
        const file = input.files[0];
        const url = URL.createObjectURL(file);
        try {
            const img = new Image();
            img.src = url;
            await img.decode();

            if (await hasNativeDataMatrix()) {
                const detector = new BarcodeDetector({ formats: ["data_matrix", "qr_code", "ean_13", "code_128"] });
                const found = await detector.detect(img);
                if (found && found.length > 0 && found[0].rawValue) {
                    report(dotnetRef, "OnBarcodeScanned", found[0].rawValue);
                    return;
                }
            }

            await loadZxing();
            const reader = new window.ZXingBrowser.BrowserMultiFormatReader();
            const result = await reader.decodeFromImageElement(img);
            if (result && result.getText()) {
                report(dotnetRef, "OnBarcodeScanned", result.getText());
            } else {
                report(dotnetRef, "OnCameraError", "Fotoğrafta okunabilir bir karekod bulunamadı. Daha net ve aydınlık bir fotoğraf deneyin.");
            }
        } catch (err) {
            report(dotnetRef, "OnCameraError", "Fotoğraftan karekod okunamadı. İlaç kutusundaki karekodu düz ve net çekmeyi deneyin.");
        } finally {
            URL.revokeObjectURL(url);
            input.value = "";
        }
    }

    function stop() {
        running = false;
        if (rafId !== null) {
            cancelAnimationFrame(rafId);
            rafId = null;
        }
        if (zxingControls && typeof zxingControls.stop === "function") {
            try { zxingControls.stop(); } catch { }
            zxingControls = null;
        }
        if (stream) {
            stream.getTracks().forEach(track => track.stop());
            stream = null;
        }
    }

    return { start, stop, scanFile };
})();
