using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Threading.Tasks;

namespace Pz4_.Net
{
    record LogEntry(string Server, DateTime Time, string Level, string Endpoint, int ResponseMs);
    record ServerInfo(string Name, string Region, int SlaMs);
    record ServerStats(string Server, string Region, int SlaMs, bool HasLogs, int Total, int Info, int Warn, int Error, double? AvgMs, int? MaxMs);

    class Program
    {
        static List<LogEntry> _logs = new();

        static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
        };

        static readonly List<ServerInfo> _servers = new()
        {
            new("web-01", "eu-central", 250),
            new("web-02", "eu-west", 300),
            new("web-03", "us-east", 350),
            new("web-04", "eu-central", 250)
        };

        static async Task Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;

            bool isRunning = true;

            while (isRunning)
            {
                Console.WriteLine("\n=== Моніторинг вебсерверів ===");
                Console.WriteLine("1. Завантажити журнали (одночасно)");
                Console.WriteLine("2. Завантажити журнали (послідовно)");
                Console.WriteLine("3. Статистика по серверах");
                Console.WriteLine("4. Порушення SLA");
                Console.WriteLine("5. Помилки за ендпоінтом");
                Console.WriteLine("6. Перевірка сервера");
                Console.WriteLine("7. Зберегти статистику по серверах у JSON-файл");
                Console.WriteLine("0. Вихід");

                int choice = ReadInt("Ваш вибір: ", 0, 7);

                isRunning = choice switch
                {
                    1 => await HandleLoadAsync(parallel: true),
                    2 => await HandleLoadAsync(parallel: false),
                    3 => HandleServerStats(),
                    4 => HandleSlaViolations(),
                    5 => HandleErrorsByEndpoint(),
                    6 => HandleCheckServer(),
                    7 => await HandleSaveReportAsync(),
                    0 => false,
                    _ => true
                };
            }

            Console.WriteLine("Роботу завершено.");
        }

        static async Task<List<LogEntry>> LoadLogsAsync(string server, int delayMs)
        {
            await Task.Delay(delayMs);
            DateTime now = DateTime.Now;

            return server switch
            {
                "web-01" => new List<LogEntry>
                {
                    new("web-01", now.AddMinutes(-55), "INFO", "/api/products", 120),
                    new("web-01", now.AddMinutes(-48), "ERROR", "/api/orders", 410),
                    new("web-01", now.AddMinutes(-42), "WARN", "/api/login", 265),
                    new("web-01", now.AddMinutes(-35), "INFO", "/api/users", 95),
                    new("web-01", now.AddMinutes(-28), "ERROR", "/api/login", 520),
                    new("web-01", now.AddMinutes(-21), "INFO", "/api/orders", 180),
                    new("web-01", now.AddMinutes(-14), "WARN", "/api/products", 240),
                    new("web-01", now.AddMinutes(-9), "ERROR", "/api/orders", 330),
                    new("web-01", now.AddMinutes(-3), "INFO", "/api/login", 110)
                },
                "web-02" => new List<LogEntry>
                {
                    new("web-02", now.AddMinutes(-60), "INFO", "/api/orders", 190),
                    new("web-02", now.AddMinutes(-52), "INFO", "/api/products", 145),
                    new("web-02", now.AddMinutes(-44), "ERROR", "/api/orders", 640),
                    new("web-02", now.AddMinutes(-37), "WARN", "/api/payments", 295),
                    new("web-02", now.AddMinutes(-30), "INFO", "/api/login", 130),
                    new("web-02", now.AddMinutes(-24), "ERROR", "/api/payments", 480),
                    new("web-02", now.AddMinutes(-17), "WARN", "/api/orders", 310),
                    new("web-02", now.AddMinutes(-11), "INFO", "/api/users", 160),
                    new("web-02", now.AddMinutes(-5), "ERROR", "/api/login", 355)
                },
                "web-03" => new List<LogEntry>
                {
                    new("web-03", now.AddMinutes(-50), "INFO", "/api/products", 110),
                    new("web-03", now.AddMinutes(-45), "INFO", "/api/orders", 175),
                    new("web-03", now.AddMinutes(-39), "WARN", "/api/products", 260),
                    new("web-03", now.AddMinutes(-32), "INFO", "/api/login", 85),
                    new("web-03", now.AddMinutes(-25), "ERROR", "/api/orders", 310),
                    new("web-03", now.AddMinutes(-19), "INFO", "/api/users", 140),
                    new("web-03", now.AddMinutes(-12), "INFO", "/api/payments", 205),
                    new("web-03", now.AddMinutes(-4), "WARN", "/api/login", 290)
                },
                _ => new List<LogEntry>()
            };
        }

        static async Task<bool> HandleLoadAsync(bool parallel)
        {
            var sources = new (string Name, int DelayMs)[]
            {
                ("web-01", 1800),
                ("web-02", 1400),
                ("web-03", 1100),
                ("web-04", 1600)
            };

            string mode = parallel ? "одночасне" : "послідовне";
            Console.WriteLine($"Завантаження журналів ({mode})...");

            var sw = Stopwatch.StartNew();
            List<LogEntry>[] parts;

            if (parallel)
            {
                var tasks = new List<Task<List<LogEntry>>>();

                foreach (var source in sources)
                {
                    tasks.Add(LoadLogsAsync(source.Name, source.DelayMs));
                }

                parts = await Task.WhenAll(tasks);
            }
            else
            {
                var sequentialParts = new List<List<LogEntry>>();

                foreach (var source in sources)
                {
                    sequentialParts.Add(await LoadLogsAsync(source.Name, source.DelayMs));
                }

                parts = sequentialParts.ToArray();
            }

            sw.Stop();
            _logs = parts.SelectMany(p => p).ToList();

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Завантажено записів: {_logs.Count} ({mode} завантаження за {sw.ElapsedMilliseconds} мс).");
            Console.ResetColor();

            return true;
        }

        static List<ServerStats> BuildServerStats()
        {
            var aggregated = _logs
                .GroupBy(l => l.Server)
                .Select(g => new
                {
                    Server = g.Key,
                    Total = g.Count(),
                    Info = g.Count(x => x.Level == "INFO"),
                    Warn = g.Count(x => x.Level == "WARN"),
                    Error = g.Count(x => x.Level == "ERROR"),
                    AvgMs = Math.Round(g.Average(x => x.ResponseMs), 1),
                    MaxMs = g.Max(x => x.ResponseMs)
                })
                .ToList();

            return _servers
                .GroupJoin(
                    aggregated,
                    s => s.Name,
                    a => a.Server,
                    (s, groups) => new { Info = s, Data = groups.FirstOrDefault() })
                .Select(x => new ServerStats(
                    x.Info.Name,
                    x.Info.Region,
                    x.Info.SlaMs,
                    x.Data is not null,
                    x.Data?.Total ?? 0,
                    x.Data?.Info ?? 0,
                    x.Data?.Warn ?? 0,
                    x.Data?.Error ?? 0,
                    x.Data?.AvgMs,
                    x.Data?.MaxMs))
                .ToList();
        }

        static bool HandleServerStats()
        {
            if (!HasData())
            {
                return true;
            }

            Console.WriteLine("\nСтатистика по серверах:");
            foreach (var s in BuildServerStats())
            {
                if (!s.HasLogs)
                {
                    Console.WriteLine($"{s.Server} ({s.Region}, SLA {s.SlaMs} мс): немає запитів");
                }
                else
                {
                    Console.WriteLine($"{s.Server} ({s.Region}, SLA {s.SlaMs} мс): усього {s.Total} | INFO: {s.Info}, WARN: {s.Warn}, ERROR: {s.Error} | середній час: {s.AvgMs:F1} мс, макс.: {s.MaxMs} мс");
                }
            }

            return true;
        }

        static bool HandleSlaViolations()
        {
            if (!HasData())
            {
                return true;
            }

            var violations =
                (from l in _logs
                 join s in _servers on l.Server equals s.Name
                 where l.ResponseMs > s.SlaMs
                 orderby l.Server, l.ResponseMs descending
                 select new
                 {
                     l.Server,
                     s.Region,
                     l.Time,
                     l.Level,
                     l.Endpoint,
                     l.ResponseMs,
                     s.SlaMs,
                     ExceededByMs = l.ResponseMs - s.SlaMs
                 })
                .ToList();

            if (!violations.Any())
            {
                Console.WriteLine("Порушень SLA не знайдено.");
                return true;
            }

            Console.WriteLine($"\nПорушення SLA ({violations.Count}):");
            foreach (var v in violations)
            {
                Console.WriteLine($"{v.Server} ({v.Region}) | {v.Time:HH:mm:ss} | {v.Level,-5} | {v.Endpoint,-14} | {v.ResponseMs} мс (SLA: {v.SlaMs} мс, +{v.ExceededByMs} мс)");
            }

            return true;
        }

        static bool HandleErrorsByEndpoint()
        {
            if (!HasData())
            {
                return true;
            }

            string endpoint = ReadNonEmpty("Введіть ендпоінт (наприклад, /api/orders): ");

            var errors = _logs
                .Where(l => l.Level == "ERROR" && string.Equals(l.Endpoint, endpoint, StringComparison.OrdinalIgnoreCase))
                .OrderBy(l => l.Time)
                .ThenBy(l => l.Server)
                .Select(l => new { l.Time, l.Server, l.Endpoint, l.ResponseMs })
                .ToList();

            if (!errors.Any())
            {
                Console.WriteLine($"Помилок рівня ERROR для ендпоінта «{endpoint}» не знайдено.");
                return true;
            }

            Console.WriteLine($"\nПомилки ERROR для {endpoint} ({errors.Count}):");
            foreach (var e in errors)
            {
                Console.WriteLine($"{e.Time:yyyy-MM-dd HH:mm:ss} | {e.Server} | {e.Endpoint} | {e.ResponseMs} мс");
            }

            return true;
        }

        static bool HandleCheckServer()
        {
            if (!HasData())
            {
                return true;
            }

            string serverName = ReadNonEmpty("Введіть назву сервера (наприклад, web-01): ");
            ServerInfo? serverInfo = _servers.FirstOrDefault(s =>
                string.Equals(s.Name, serverName, StringComparison.OrdinalIgnoreCase));

            if (serverInfo is null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Сервер «{serverName}» не знайдено у довіднику.");
                Console.ResetColor();
                return true;
            }

            var serverLogs = _logs
                .Where(l => string.Equals(l.Server, serverInfo.Name, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (!serverLogs.Any())
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"Сервер {serverInfo.Name}: немає даних для перевірки.");
                Console.ResetColor();
                return true;
            }

            bool allWithinSla = serverLogs.All(l => l.ResponseMs <= serverInfo.SlaMs);

            if (allWithinSla)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"Сервер {serverInfo.Name}: усі запити ({serverLogs.Count}) вклалися в SLA ({serverInfo.SlaMs} мс).");
            }
            else
            {
                int exceededCount = serverLogs.Count(l => l.ResponseMs > serverInfo.SlaMs);
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Сервер {serverInfo.Name}: порушення SLA у {exceededCount} з {serverLogs.Count} запитів (ліміт: {serverInfo.SlaMs} мс).");
            }

            Console.ResetColor();
            return true;
        }

        static async Task<bool> HandleSaveReportAsync()
        {
            if (!HasData())
            {
                return true;
            }

            var report = BuildServerStats()
                .Select(s => new
                {
                    s.Server,
                    s.Region,
                    s.SlaMs,
                    Status = s.HasLogs ? "є дані" : "немає запитів",
                    TotalRequests = s.Total,
                    Levels = new { INFO = s.Info, WARN = s.Warn, ERROR = s.Error },
                    AvgResponseMs = s.AvgMs,
                    MaxResponseMs = s.MaxMs
                })
                .ToList();

            string json = JsonSerializer.Serialize(report, _jsonOptions);
            string filePath = "report.json";

            try
            {
                await File.WriteAllTextAsync(filePath, json);
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"Звіт збережено у файл {Path.GetFullPath(filePath)}");
                Console.ResetColor();
            }
            catch (IOException ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"Не вдалося зберегти звіт: {ex.Message}");
                Console.ResetColor();
            }

            return true;
        }

        static bool HasData()
        {
            if (_logs.Count > 0)
            {
                return true;
            }

            Console.WriteLine("Немає даних. Спочатку завантажте журнали (пункт 1 або 2).");
            return false;
        }

        static string ReadNonEmpty(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string? input = Console.ReadLine();

                if (!string.IsNullOrWhiteSpace(input))
                {
                    return input.Trim();
                }

                Console.WriteLine("Значення не може бути порожнім.");
            }
        }

        static int ReadInt(string prompt, int min = int.MinValue, int max = int.MaxValue)
        {
            while (true)
            {
                Console.Write(prompt);
                string? input = Console.ReadLine();

                if (int.TryParse(input, out int value) && value >= min && value <= max)
                {
                    return value;
                }

                Console.WriteLine($"Некоректне значення. Введіть ціле число від {min} до {max}.");
            }
        }
    }
}