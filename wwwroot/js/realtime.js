let socket;
let audioContext;
let audioWorkletNode;
let source;
let playbackContext;
let nextStartTime = 0;
let isRecording = false;

const btnStart = document.getElementById('btn-start-call');
const btnEnd = document.getElementById('btn-end-call');
const callStatus = document.getElementById('call-status');
const voiceIndicator = document.getElementById('voice-indicator');
const transcriptContainer = document.getElementById('transcript-container');

btnStart.addEventListener('click', startCall);
btnEnd.addEventListener('click', endCall);

async function startCall() {
    try {
        isRecording = true;
        btnStart.classList.add('d-none');
        btnEnd.classList.remove('d-none');
        callStatus.innerText = "Conectando...";

        // --- Setup Audio ---
        audioContext = new AudioContext({ sampleRate: 16000 });
        await audioContext.audioWorklet.addModule('/js/audio-processor.js');

        playbackContext = new AudioContext({ sampleRate: 24000 }); // OpenAI sends 24kHz usually
        nextStartTime = playbackContext.currentTime;

        const stream = await navigator.mediaDevices.getUserMedia({ 
            audio: {
                echoCancellation: true,
                noiseSuppression: true,
                autoGainControl: true
            } 
        });
        source = audioContext.createMediaStreamSource(stream);
        audioWorkletNode = new AudioWorkletNode(audioContext, 'audio-processor');

        // --- Setup WebSocket ---
        const protocol = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
        socket = new WebSocket(`${protocol}//${window.location.host}/chat-voz-ws`);

        socket.onopen = () => {
            const name = window.BOT_NAME || "Asistente";
            callStatus.innerText = `En llamada con ${name}`;
            voiceIndicator.classList.replace('voice-inactive', 'voice-active-assistant');
            source.connect(audioWorkletNode);
            audioWorkletNode.connect(audioContext.destination);
        };

        socket.onmessage = async (event) => {
            if (event.data instanceof Blob) {
                // Audio delta from bridge (if bridge sends raw pcm)
                // But our bridge sends JSON for events
            } else {
                const msg = JSON.parse(event.data);
                handleServerEvent(msg);
            }
        };

        audioWorkletNode.port.onmessage = (event) => {
            if (socket && socket.readyState === WebSocket.OPEN) {
                const pcm16 = event.data;
                const base64 = btoa(String.fromCharCode(...new Uint8Array(pcm16.buffer)));
                socket.send(JSON.stringify({
                    type: "input_audio_buffer.append",
                    audio: base64
                }));
            }
        };

        socket.onclose = (event) => {
            try {
                console.warn("WebSocket closed:", event.code, event.reason);
            } catch { /* ignore */ }
            endCall();
        };

    } catch (err) {
        console.error("Error al iniciar llamada:", err);
        alert("No se pudo iniciar la llamada: " + err.message);
        endCall();
    }
}
let userItemIds = new Set();
let currentItemId = null;
let liveTranscriptElement = null;
let liveTranscriptText = "";

function handleServerEvent(msg) {
    console.log("Evento OpenAI:", msg.type, msg);
    switch (msg.type) {

        // NUEVO: detectar items del usuario
        case "conversation.item.created":
            if (msg.item && msg.item.role === "user") {
                userItemIds.add(msg.item.id);
            }
            break;

        case "response.audio.delta":
            playAudioDelta(msg.delta);
            break;

        case "input_audio_buffer.speech_started":
            stopPlayback();
            // Solo cancelamos la respuesta si el bot estaba "hablando" para evitar cancelar en bucle
            // por detecciones repetidas del VAD.
            if (
                voiceIndicator.classList.contains('voice-active-assistant') &&
                socket &&
                socket.readyState === WebSocket.OPEN
            ) {
                socket.send(JSON.stringify({ type: "response.cancel" }));
            }
            voiceIndicator.classList.replace('voice-active-assistant', 'voice-active-user');
            break;

        case "input_audio_buffer.speech_stopped":
            voiceIndicator.classList.replace('voice-active-user', 'voice-active-assistant');
            break;

        case "response.audio_transcript.delta":
            updateLiveTranscript(msg.item_id, userItemIds.has(msg.item_id) ? "Tú" : "Asistente", msg.delta);
            break;

        case "response.audio_transcript.done":
            // Finalizar el elemento live si coincide el ID
            if (currentItemId === msg.item_id && liveTranscriptElement) {
                const liveSpan = liveTranscriptElement.querySelector('.live-text');
                if (liveSpan) liveSpan.innerText = msg.transcript;
                commitLiveTranscript();
            } else {
                appendTranscript(userItemIds.has(msg.item_id) ? "Tú" : "Asistente", msg.transcript);
            }
            if (userItemIds.has(msg.item_id)) userItemIds.delete(msg.item_id);
            break;

        // Mantener estos por si acaso llegan en algún caso
        case "conversation.item.input_audio_transcription.completed":
        case "conversation.item.transcription.completed":
            if (currentItemId !== msg.item_id) {
                appendTranscript("Tú", msg.transcript || msg.text);
            }
            break;

        case "response.text.delta":
            // Ignoramos texto si ya tenemos transcripción de audio para evitar duplicados
            break;

        case "response.text.done":
            if (currentItemId === msg.item_id) commitLiveTranscript();
            break;

        case "error":
            console.error("OpenAI Error:", msg.error);
            showError("Error de OpenAI: " + msg.error.message);
            break;
    }
}

const errorContainer = document.getElementById('error-container');

function showError(text) {
    if (errorContainer) {
        errorContainer.innerText = text;
        errorContainer.classList.remove('d-none');
        setTimeout(() => errorContainer.classList.add('d-none'), 5000);
    }
}

function updateLiveTranscript(itemId, sender, delta) {
    if (currentItemId !== itemId) {
        commitLiveTranscript();
        currentItemId = itemId;
        
        liveTranscriptElement = document.createElement('div');
        const name = (sender === "Asistente" && window.BOT_NAME) ? window.BOT_NAME : sender;
        liveTranscriptElement.innerHTML = `<strong>${name}:</strong> <span class="live-text"></span>`;
        transcriptContainer.appendChild(liveTranscriptElement);
        liveTranscriptText = "";
    }

    liveTranscriptText += delta;
    const liveSpan = liveTranscriptElement.querySelector('.live-text');
    if (liveSpan) liveSpan.innerText = liveTranscriptText;
    
    transcriptContainer.scrollTop = transcriptContainer.scrollHeight;

    const welcome = transcriptContainer.querySelector('.italic');
    if (welcome) welcome.remove();
}

function commitLiveTranscript() {
    liveTranscriptElement = null;
    liveTranscriptText = "";
    currentItemId = null;
}

let activeSources = [];

function playAudioDelta(base64) {
    const binary = atob(base64);
    const bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);

    const pcm16 = new Int16Array(bytes.buffer);
    const float32 = new Float32Array(pcm16.length);
    for (let i = 0; i < pcm16.length; i++) float32[i] = pcm16[i] / 32768;

    const buffer = playbackContext.createBuffer(1, float32.length, 24000);
    buffer.copyToChannel(float32, 0);

    const source = playbackContext.createBufferSource();
    source.buffer = buffer;
    source.connect(playbackContext.destination);

    const startTime = Math.max(nextStartTime, playbackContext.currentTime);
    source.start(startTime);
    nextStartTime = startTime + buffer.duration;

    activeSources.push(source);
    source.onended = () => {
        activeSources = activeSources.filter(s => s !== source);
    };
}

function stopPlayback() {
    activeSources.forEach(s => {
        try { s.stop(); } catch (e) { }
    });
    activeSources = [];
    nextStartTime = playbackContext.currentTime;
}

function endCall() {
    isRecording = false;
    if (socket && socket.readyState === WebSocket.OPEN) {
        socket.close();
    }
    
    // Safely close audio contexts
    if (audioContext && audioContext.state !== 'closed') {
        audioContext.close().catch(e => console.warn("Error closing audioContext:", e));
    }
    if (playbackContext && playbackContext.state !== 'closed') {
        playbackContext.close().catch(e => console.warn("Error closing playbackContext:", e));
    }

    btnStart.classList.remove('d-none');
    btnEnd.classList.add('d-none');
    callStatus.innerText = "Llamada finalizada";
    voiceIndicator.className = "voice-indicator voice-inactive mb-3";
    
    // Reset state
    socket = null;
    audioContext = null;
    playbackContext = null;
}

function appendTranscript(sender, text) {
    if (!text) return;
    const name = (sender === "Asistente" && window.BOT_NAME) ? window.BOT_NAME : sender;
    const div = document.createElement('div');
    div.innerHTML = `<strong>${name}:</strong> ${text}`;
    transcriptContainer.appendChild(div);
    transcriptContainer.scrollTop = transcriptContainer.scrollHeight;

    const welcome = transcriptContainer.querySelector('.italic');
    if (welcome) welcome.remove();
}
