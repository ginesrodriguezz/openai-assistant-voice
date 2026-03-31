using Microsoft.AspNetCore.Mvc;
using OpenAIWeb.Models.ViewModels;
using OpenAIWeb.Models.Core;
using OpenAIWeb.Services.Interfaces;
using OpenAIWeb.Services.Chat;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenAIWeb.Controllers
{
    public class LeaveMessageController : Controller
    {
        private readonly IMessageStorageService _messageStorageService;

        public LeaveMessageController(IMessageStorageService messageStorageService)
        {
            _messageStorageService = messageStorageService;
        }

        public IActionResult Index(string? from, string? to, string? q, int page = 1, int pageSize = 25)
        {
            var messages = _messageStorageService.GetAll();

            DateTime? fromDt = TryParseDate(from);
            DateTime? toDt = TryParseDate(to);

            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 5, 100);

            IEnumerable<UserMessage> filtered = messages;

            if (fromDt.HasValue)
                filtered = filtered.Where(m => m.CreatedAt >= fromDt.Value.Date);

            if (toDt.HasValue)
            {
                var toInclusive = toDt.Value.Date.AddDays(1).AddTicks(-1);
                filtered = filtered.Where(m => m.CreatedAt <= toInclusive);
            }

            if (!string.IsNullOrWhiteSpace(q))
            {
                var qNorm = q.Trim();
                filtered = filtered.Where(m =>
                    (m.CallerName != null && m.CallerName.Contains(qNorm, StringComparison.OrdinalIgnoreCase)) ||
                    (m.CallerPhone != null && m.CallerPhone.Contains(qNorm, StringComparison.OrdinalIgnoreCase)) ||
                    (m.MessageText != null && m.MessageText.Contains(qNorm, StringComparison.OrdinalIgnoreCase)) ||
                    (m.SessionId != null && m.SessionId.Contains(qNorm, StringComparison.OrdinalIgnoreCase))
                );
            }

            filtered = filtered.OrderByDescending(m => m.CreatedAt);

            var filteredList = filtered.ToList();
            var totalCount = filteredList.Count;
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            if (totalPages == 0) totalPages = 1;
            page = Math.Min(page, totalPages);

            var items = filteredList
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var totalSessions = filteredList
                .Select(m => m.SessionId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            var lastAt = filteredList.Any() ? filteredList.Max(m => (DateTime?)m.CreatedAt) : null;

            var vm = new LeaveMessageIndexViewModel
            {
                Items = items,
                From = fromDt,
                To = toDt,
                Query = q,
                PageIndex = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                TotalSessions = totalSessions,
                LastAt = lastAt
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

