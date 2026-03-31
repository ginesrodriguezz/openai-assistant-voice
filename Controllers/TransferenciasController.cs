using Microsoft.AspNetCore.Mvc;
using System.Linq;
using OpenAIWeb.Models.ViewModels;
using OpenAIWeb.Models.Core;
using OpenAIWeb.Services.Interfaces;
using OpenAIWeb.Services.Chat;

namespace OpenAIWeb.Controllers
{
    public class TransferenciasController : Controller
    {
        private readonly IConversationLogService _logService;

        public TransferenciasController(IConversationLogService logService)
        {
            _logService = logService;
        }

        public IActionResult Index(string? from, string? to, string? convType, string? q, int page = 1, int pageSize = 25)
        {
            var conversations = _logService.GetAll();

            DateTime? fromDt = TryParseDate(from);
            DateTime? toDt = TryParseDate(to);

            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);

            IEnumerable<ConversationLog> filteredConvs = conversations;

            if (fromDt.HasValue)
                filteredConvs = filteredConvs.Where(c => c.StartedAt >= fromDt.Value.Date);

            if (toDt.HasValue)
            {
                var toInclusive = toDt.Value.Date.AddDays(1).AddTicks(-1);
                filteredConvs = filteredConvs.Where(c => c.StartedAt <= toInclusive);
            }

            if (!string.IsNullOrWhiteSpace(convType) && convType != "all")
                filteredConvs = filteredConvs.Where(c => string.Equals(c.Type, convType, System.StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(q))
            {
                var qNorm = q.Trim();
                filteredConvs = filteredConvs.Where(c =>
                    (c.Id != null && c.Id.Contains(qNorm, System.StringComparison.OrdinalIgnoreCase)) ||
                    (c.SessionId != null && c.SessionId.Contains(qNorm, System.StringComparison.OrdinalIgnoreCase))
                );
            }

            var rows = filteredConvs
                .Select(conv =>
                {
                    var transferCallCount = 0;
                    var transferByIntentionCount = 0;
                    var failureTransferSuggestionCount = 0;

                    foreach (var msg in conv.Messages)
                    {
                        var tools = msg.ToolsExecuted ?? new List<string>();
                        var msgTransferCalls = tools.Count(t => string.Equals(t, "transfer_call", StringComparison.OrdinalIgnoreCase));

                        if (msgTransferCalls > 0)
                        {
                            transferCallCount += msgTransferCalls;

                            if (msg.DetectedIntents != null && msg.DetectedIntents.Contains("human_escalation"))
                                transferByIntentionCount += msgTransferCalls;
                        }

                        if (!string.IsNullOrWhiteSpace(msg.Error) &&
                            string.Equals(msg.Error, "Tool loop limit exceeded", StringComparison.OrdinalIgnoreCase))
                        {
                            failureTransferSuggestionCount++;
                        }
                    }

                    return new TransferConversationRow
                    {
                        ConversationId = conv.Id,
                        SessionId = conv.SessionId,
                        Type = conv.Type,
                        StartedAt = conv.StartedAt,
                        TransferCallCount = transferCallCount,
                        TransferByIntentionCount = transferByIntentionCount,
                        TransferSuggestionsByFailureCount = failureTransferSuggestionCount
                    };
                })
                .Where(r => r.TransferCallCount > 0 || r.TransferSuggestionsByFailureCount > 0)
                .OrderByDescending(r => r.StartedAt)
                .ToList();

            var totalCount = rows.Count;
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            if (totalPages == 0) totalPages = 1;
            page = Math.Min(page, totalPages);

            var items = rows
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var vm = new TransferenciasIndexViewModel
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

                TotalConversationsWithTransfers = rows.Count,
                TotalTransferCallCount = rows.Sum(r => r.TransferCallCount),
                TotalTransferByIntentionCount = rows.Sum(r => r.TransferByIntentionCount),
                TotalTransferSuggestionsByFailureCount = rows.Sum(r => r.TransferSuggestionsByFailureCount)
            };

            return View(vm);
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

