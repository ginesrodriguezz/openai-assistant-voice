# OpenAI Realtime Voice & Text Assistant (ASP.NET Core 9)

Este proyecto es un asistente de IA avanzado capaz de interactuar mediante **voz en tiempo real** (WebSockets) y **texto**, diseñado específicamente para entornos clínicos o de servicios, utilizando la infraestructura de OpenAI.

## 🚀 Características Principales

- **🎙️ Voz en Tiempo Real**: Integración completa con la Realtime API de OpenAI para conversaciones fluidas y de baja latencia.
- **💬 Chat Multimodal**: Soporte para chat de texto convencional con historial y detección de intenciones.
- **🏗️ Arquitectura Modular**:
  - **Gestión de Citas**: Flujo completo para consultar disponibilidad, agendar, reprogramar y cancelar citas.
  - **Información del Centro**: Módulo dinámico para proporcionar datos sobre servicios, horarios y profesionales.
  - **Recogida de Mensajes**: Capacidad para dejar mensajes si el asistente no puede resolver una duda.
  - **Escalado Humano**: Detección de situaciones que requieren intervención de una persona real.
- **⚙️ Configuración Dinámica**: Control total sobre la identidad del bot, tono, estilo de comunicación y módulos habilitados a través de un simple archivo JSON.
- **🛡️ Guardrails**: Sistema centralizado de rate limiting y preprocesamiento de entrada para asegurar la eficiencia y seguridad.

## 🛠️ Tecnologías Utilizadas

- **Backend**: ASP.NET Core 9 (MVC)
- **IA**: OpenAI API (Chat Completions, Realtime, Whisper STT, TTS-1)
- **Frontend**: Vanilla JavaScript, Bootstrap 5, WebSockets
- **Comunicación**: Audio PCM16 (16kHz/24kHz) procesado mediante AudioWorklets.

## 📋 Requisitos Previos

- .NET 9 SDK
- Una clave de API de OpenAI con acceso a los modelos `gpt-4o-mini-realtime-preview`.

## ⚙️ Configuración

1. Clona el repositorio.
2. Localiza el archivo `configai.example.json` en la raíz del proyecto.
3. Crea una copia llamada `configai.json`.
4. Introduce tu `ApiKey` en el campo correspondiente:
   ```json
   {
     "ApiKey": "TU_OPENAI_API_KEY_AQUI",
     ...
   }
   ```
   > [!IMPORTANT]
   > El archivo `configai.json` está incluido en el `.gitignore` por defecto para proteger tu clave de API.

## 🏃 Cómo Ejecutar

1. Abre una terminal en la carpeta del proyecto.
2. Ejecuta el comando:
   ```bash
   dotnet run
   ```
3. Accede a `https://localhost:PORT` en tu navegador.

## 📂 Estructura del Proyecto

- `/Controllers`: Manejo de las rutas de la web y API de chat.
- `/Handlers`: Implementación del Bridge WebSocket para la Realtime API.
- `/Services`: Lógica de negocio (OpenAI, Citas, Configuración, etc.).
- `/Modules`: Definición de los distintos módulos de capacidad del asistente.
- `/wwwroot`: Recursos estáticos y lógica de audio en el cliente.

## ✒️ Autor

Proyecto desarrollado por **Ginés Rodriguez**.

---
*Este proyecto se distribuye con fines educativos y como demostración técnica de capacidades de IA en tiempo real.*
