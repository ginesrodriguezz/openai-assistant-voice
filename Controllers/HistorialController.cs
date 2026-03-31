using Microsoft.AspNetCore.Mvc;
using OpenAIWeb.Services.Interfaces;
using OpenAIWeb.Services.Chat;
using OpenAIWeb.Models.ViewModels;
using OpenAIWeb.Models.Core;
using System.Linq;

namespace OpenAIWeb.Controllers
{
    public class HistorialController : Controller
    {
        private readonly IConversationLogService _logService;

        public HistorialController(IConversationLogService logService)
        {
            _logService = logService;
        }

        public IActionResult Index(string? from, string? to, string? convType, string? q, int page = 1, int pageSize = 25)
        {
            var conversations = _logService.GetAll();

            DateTime? fromDt = TryParseDate(from);
            DateTime? toDt = TryParseDate(to);

            // Normalizar parámetros
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);

            IEnumerable<ConversationLog> filtered = conversations;

            if (fromDt.HasValue)
                filtered = filtered.Where(c => c.StartedAt >= fromDt.Value.Date);

            if (toDt.HasValue)
            {
                var toInclusive = toDt.Value.Date.AddDays(1).AddTicks(-1);
                filtered = filtered.Where(c => c.StartedAt <= toInclusive);
            }

            if (!string.IsNullOrWhiteSpace(convType) && convType != "all")
                filtered = filtered.Where(c => string.Equals(c.Type, convType, System.StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(q))
            {
                var qNorm = q.Trim();
                filtered = filtered.Where(c =>
                    (c.Id != null && c.Id.Contains(qNorm, System.StringComparison.OrdinalIgnoreCase)) ||
                    (c.SessionId != null && c.SessionId.Contains(qNorm, System.StringComparison.OrdinalIgnoreCase))
                );
            }

            filtered = filtered.OrderByDescending(c => c.StartedAt);

            var filteredList = filtered.ToList();
            var totalCount = filteredList.Count();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            if (totalPages == 0) totalPages = 1;
            page = Math.Min(page, totalPages);

            var items = filteredList
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var vm = new HistorialIndexViewModel
            {
                Items = items,
                From = fromDt,
                To = toDt,
                ConversationType = convType,
                Query = q,
                PageIndex = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,

                TotalPeticiones = filteredList.Sum(c => c.TotalRequests),
                TotalInputTokens = filteredList.Sum(c => c.TotalInputTokens),
                TotalOutputTokens = filteredList.Sum(c => c.TotalOutputTokens),
                TotalChatCost = filteredList.Sum(c => c.TotalChatCost),
                TotalTtsCost = filteredList.Sum(c => c.TotalTtsCost),
                TotalSttCost = filteredList.Sum(c => c.TotalSttCost),
                TotalCost = filteredList.Sum(c => c.TotalCost)
            };

            return View(vm);
        }

        public IActionResult Detail(string id)
        {
            var conv = _logService.GetById(id);
            if (conv == null) return NotFound();
            return View(conv);
        }

        private static DateTime? TryParseDate(string? s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return null;

            if (DateTime.TryParse(s, out var dt))
                return dt;

            return null;
        }
    }
}
