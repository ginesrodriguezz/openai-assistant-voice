using System;
using System.Collections.Generic;

namespace OpenAIWeb.Models.ViewModels
{
    public class TransferConversationRow
    {
        public string ConversationId { get; set; } = string.Empty;
        public string SessionId { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty; // "text" | "voice"
        public DateTime StartedAt { get; set; }

        public int TransferCallCount { get; set; }
        public int TransferByIntentionCount { get; set; }
        public int TransferSuggestionsByFailureCount { get; set; }
    }

    public class TransferenciasIndexViewModel
    {
        public List<TransferConversationRow> Items { get; set; } = new();

        // Filtros
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public string? ConversationType { get; set; } // "voice" | "text" | null/all
        public string? Query { get; set; } // búsqueda por ConversationId (simple)

        // Paginación
        public int PageIndex { get; set; } = 1; // 1-based
        public int PageSize { get; set; } = 25;
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public bool HasPrev => PageIndex > 1;
        public bool HasNext => PageIndex < TotalPages;

        // Métricas (sobre el conjunto filtrado total)
        public int TotalConversationsWithTransfers { get; set; }
        public int TotalTransferCallCount { get; set; }
        public int TotalTransferByIntentionCount { get; set; }
        public int TotalTransferSuggestionsByFailureCount { get; set; }
    }
}
