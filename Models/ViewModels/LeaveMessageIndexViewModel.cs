using System;
using System.Collections.Generic;

using OpenAIWeb.Models.Core;

namespace OpenAIWeb.Models.ViewModels
{
    public class LeaveMessageIndexViewModel
    {
        public List<UserMessage> Items { get; set; } = new();

        // Filtros
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public string? Query { get; set; } // nombre/teléfono/mensaje/session (búsqueda simple)

        // Paginación
        public int PageIndex { get; set; } = 1; // 1-based
        public int PageSize { get; set; } = 25;
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public bool HasPrev => PageIndex > 1;
        public bool HasNext => PageIndex < TotalPages;

        // Métricas agregadas (sobre el conjunto filtrado total)
        public int TotalSessions { get; set; }
        public DateTime? LastAt { get; set; }
    }
}

