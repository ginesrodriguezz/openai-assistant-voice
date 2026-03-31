using System;
using System.Collections.Generic;

using OpenAIWeb.Models.Core;

namespace OpenAIWeb.Models.ViewModels
{
    public class HistorialIndexViewModel
    {
        public List<ConversationLog> Items { get; set; } = new();

        // Filtros
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public string? ConversationType { get; set; } // "voice" | "text" | null/all
        public string? Query { get; set; }

        // Paginación
        public int PageIndex { get; set; } = 1; // 1-based
        public int PageSize { get; set; } = 25;
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public bool HasPrev => PageIndex > 1;
        public bool HasNext => PageIndex < TotalPages;

        // Métricas agregadas (sobre el conjunto filtrado total)
        public int TotalPeticiones { get; set; }
        public int TotalInputTokens { get; set; }
        public int TotalOutputTokens { get; set; }
        public decimal TotalChatCost { get; set; }
        public decimal TotalTtsCost { get; set; }
        public decimal TotalSttCost { get; set; }
        public decimal TotalCost { get; set; }
    }
}

