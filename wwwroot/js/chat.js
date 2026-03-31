let mediaRecorder;
let audioChunks = [];

document.addEventListener('DOMContentLoaded', () => {
    const btnSend = document.getElementById('btn-send');
    const btnRecord = document.getElementById('btn-record');
    const inputMessage = document.getElementById('input-message');
    const chatContainer = document.getElementById('chat-container');
    const statusBadge = document.getElementById('status-badge');
    const recordingStatus = document.getElementById('recording-status');
    const audioPlayer = document.getElementById('audio-player');

    // --- Enviar Mensaje de Texto ---
    btnSend.addEventListener('click', sendMessage);
    inputMessage.addEventListener('keypress', (e) => {
        if (e.key === 'Enter') sendMessage();
    });

    async function sendMessage() {
        const text = inputMessage.value.trim();
        if (!text) return;

        appendMessage('Tú', text, 'user-message');
        inputMessage.value = '';
        showTypingIndicator(true);

        try {
            const response = await fetch('/Chat/SendMessage', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: `message=${encodeURIComponent(text)}`
            });

            const data = await response.json();
            if (data.error) throw new Error(data.error);

            appendMessage(window.BOT_NAME || 'Asistente', data.response, 'ai-message');
        } catch (err) {
            appendMessage('Error', err.message, 'bg-warning');
        } finally {
            showTypingIndicator(false);
        }
    }

    // --- Grabar Voz (Dictado -> Texto) ---
    btnRecord.addEventListener('click', toggleRecording);

    async function toggleRecording() {
        if (mediaRecorder && mediaRecorder.state === 'recording') {
            stopRecording();
            return;
        }

        try {
            const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
            mediaRecorder = new MediaRecorder(stream);
            audioChunks = [];

            mediaRecorder.ondataavailable = (e) => audioChunks.push(e.data);
            mediaRecorder.onstop = processAudio;

            // --- Simple VAD for Text Chat ---
            const audioCtx = new AudioContext();
            const source = audioCtx.createMediaStreamSource(stream);
            const analyser = audioCtx.createAnalyser();
            analyser.fftSize = 512;
            source.connect(analyser);

            const dataArray = new Uint8Array(analyser.frequencyBinCount);
            let silenceStart = null;
            const SILENCE_THRESHOLD = 10; // Adjust based on testing
            const SILENCE_DURATION = 1500; // 1.5 seconds of silence

            const checkSilence = () => {
                if (mediaRecorder.state !== 'recording') {
                    audioCtx.close();
                    return;
                }

                analyser.getByteFrequencyData(dataArray);
                const volume = dataArray.reduce((a, b) => a + b) / dataArray.length;

                if (volume < SILENCE_THRESHOLD) {
                    if (!silenceStart) silenceStart = Date.now();
                    else if (Date.now() - silenceStart > SILENCE_DURATION) {
                        console.log("VAD: Silencio detectado, deteniendo grabación...");
                        stopRecording();
                        audioCtx.close();
                        return;
                    }
                } else {
                    silenceStart = null;
                }
                requestAnimationFrame(checkSilence);
            };

            mediaRecorder.start();
            checkSilence();
            btnRecord.classList.replace('btn-outline-danger', 'btn-danger');
            recordingStatus.classList.remove('d-none');
        } catch (err) {
            alert('No se pudo acceder al micrófono: ' + err.message);
        }
    }

    function stopRecording() {
        if (mediaRecorder && mediaRecorder.state === 'recording') {
            mediaRecorder.stop();
            btnRecord.classList.replace('btn-danger', 'btn-outline-danger');
            recordingStatus.classList.add('d-none');
        }
    }

    async function processAudio() {
        showTypingIndicator(true);
        const audioBlob = new Blob(audioChunks, { type: 'audio/wav' });
        const formData = new FormData();
        formData.append('audioFile', audioBlob, 'record.wav');

        try {
            // 1. STT: Transcribir lo que dijo el usuario
            const responseStt = await fetch('/Chat/SpeechToText', {
                method: 'POST',
                body: formData
            });
            const dataStt = await responseStt.json();
            if (dataStt.error) throw new Error(dataStt.error);

            appendMessage('Tú (Voz)', dataStt.text, 'user-message');

            // 2. Chat: Obtener respuesta de la IA (Solo texto)
            const responseChat = await fetch('/Chat/SendMessage', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: `message=${encodeURIComponent(dataStt.text)}`
            });
            const dataChat = await responseChat.json();
            if (dataChat.error) throw new Error(dataChat.error);

            appendMessage(window.BOT_NAME || 'Asistente', dataChat.response, 'ai-message');

        } catch (err) {
            appendMessage('Error', err.message, 'bg-warning');
        } finally {
            showTypingIndicator(false);
        }
    }

    // --- Helpers ---
    function appendMessage(sender, text, cssClass) {
        const div = document.createElement('div');
        div.className = `message ${cssClass}`;
        div.innerHTML = `<strong>${sender}:</strong> ${text}`;
        chatContainer.appendChild(div);
        chatContainer.scrollTop = chatContainer.scrollHeight;
        
        const welcome = chatContainer.querySelector('.italic');
        if (welcome) welcome.remove();
    }

    function showTypingIndicator(show) {
        let indicator = document.getElementById('typing-indicator');
        if (show) {
            if (!indicator) {
                indicator = document.createElement('div');
                indicator.id = 'typing-indicator';
                indicator.className = 'typing mb-2';
                indicator.innerHTML = '<span></span><span></span><span></span>';
                chatContainer.appendChild(indicator);
            }
        } else if (indicator) {
            indicator.remove();
        }
        chatContainer.scrollTop = chatContainer.scrollHeight;
        btnSend.disabled = show;
        btnRecord.disabled = show;
    }
});
