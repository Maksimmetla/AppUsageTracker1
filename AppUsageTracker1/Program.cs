using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Timers;

namespace AppUsageTracker1
{
    class Program
    {
        private static Dictionary<string, AppInfo> _apps = new Dictionary<string, AppInfo>();
        private static System.Timers.Timer _timer;
        private static string _currentActiveWindow = "";
        private static DateTime _currentStartTime;

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern int GetWindowTextW(IntPtr hWnd, [Out] char[] text, int maxCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        static void Main(string[] args)
        {
            Console.Title = "App Usage Tracker";
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=== App Usage Tracker ===");
            Console.ResetColor();
            Console.WriteLine("Нажмите:");
            Console.WriteLine("  S - Показать статистику");
            Console.WriteLine("  D - Удалить приложение");
            Console.WriteLine("  Q - Выйти");
            Console.WriteLine("  (приложение работает в фоне)\n");

            LoadData();
            StartTracking();

            while (true)
            {
                var key = Console.ReadKey(true).Key;
                switch (key)
                {
                    case ConsoleKey.S:
                        ShowStats();
                        break;
                    case ConsoleKey.D:
                        DeleteApp();
                        break;
                    case ConsoleKey.Q:
                        SaveData();
                        Console.WriteLine("\nВыход...");
                        return;
                }
            }
        }

        static void StartTracking()
        {
            _timer = new System.Timers.Timer(1000);
            _timer.Elapsed += TrackActiveWindow;
            _timer.Start();
            Console.WriteLine("✓ Отслеживание запущено\n");
        }

        static void TrackActiveWindow(object sender, ElapsedEventArgs e)
        {
            try
            {
                IntPtr handle = GetForegroundWindow();
                if (handle == IntPtr.Zero) return;

                GetWindowThreadProcessId(handle, out uint processId);
                string windowTitle = GetWindowTitle(handle);

                if (string.IsNullOrEmpty(windowTitle)) return;

                Process process = Process.GetProcessById((int)processId);
                string appName = process.ProcessName;
                string appPath = "";

                try
                {
                    appPath = process.MainModule.FileName;
                }
                catch { }

                string appKey = appName;

                if (_currentActiveWindow != appKey)
                {
                    if (!string.IsNullOrEmpty(_currentActiveWindow) && _apps.ContainsKey(_currentActiveWindow))
                    {
                        var timeSpent = DateTime.Now - _currentStartTime;
                        _apps[_currentActiveWindow].TotalTime += timeSpent;
                        _apps[_currentActiveWindow].LastUsed = DateTime.Now;
                    }

                    _currentActiveWindow = appKey;
                    _currentStartTime = DateTime.Now;

                    if (!_apps.ContainsKey(appKey))
                    {
                        _apps[appKey] = new AppInfo
                        {
                            Name = appName,
                            Path = appPath,
                            TotalTime = TimeSpan.Zero,
                            LastUsed = DateTime.Now
                        };
                    }
                }
            }
            catch { }
        }

        static string GetWindowTitle(IntPtr hWnd)
        {
            char[] title = new char[256];
            int length = GetWindowTextW(hWnd, title, title.Length);
            return new string(title, 0, length);
        }

        static void ShowStats()
        {
            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=== Статистика использования ===");
            Console.ResetColor();
            Console.WriteLine();

            var sorted = _apps.OrderByDescending(x => x.Value.TotalTime).Take(15);

            int i = 1;
            foreach (var app in sorted)
            {
                Console.WriteLine($"{i++}. {app.Value.Name}");
                Console.WriteLine($"   Время: {app.Value.TotalTime:hh\\:mm\\:ss}");
                Console.WriteLine($"   Путь: {(string.IsNullOrEmpty(app.Value.Path) ? "Неизвестно" : app.Value.Path)}");
                Console.WriteLine($"   Последний запуск: {app.Value.LastUsed:dd.MM.yyyy HH:mm}");
                Console.WriteLine();
            }

            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("Нажмите любую клавишу для продолжения...");
            Console.ResetColor();
            Console.ReadKey();
            Console.Clear();
        }

        static void DeleteApp()
        {
            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("=== Удаление приложения ===");
            Console.ResetColor();
            Console.WriteLine();

            var apps = _apps.OrderByDescending(x => x.Value.TotalTime).ToList();

            if (apps.Count == 0)
            {
                Console.WriteLine("Нет данных об приложениях");
                Console.ReadKey();
                return;
            }

            for (int i = 0; i < Math.Min(20, apps.Count); i++)
            {
                Console.WriteLine($"{i + 1}. {apps[i].Value.Name}");
            }

            Console.Write("\nВведите номер приложения для удаления (или 0 для отмены): ");
            if (int.TryParse(Console.ReadLine(), out int choice) && choice > 0 && choice <= apps.Count)
            {
                var appToDelete = apps[choice - 1].Value;

                if (!string.IsNullOrEmpty(appToDelete.Path) && File.Exists(appToDelete.Path))
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine($"\nВы уверены, что хотите удалить {appToDelete.Name}? (y/n)");
                    Console.ResetColor();

                    if (Console.ReadKey().Key == ConsoleKey.Y)
                    {
                        try
                        {
                            File.Delete(appToDelete.Path);
                            _apps.Remove(apps[choice - 1].Key);
                            Console.WriteLine($"\n✓ {appToDelete.Name} удалён!");
                        }
                        catch (Exception ex)
                        {
                            Console.ForegroundColor = ConsoleColor.Red;
                            Console.WriteLine($"\nОшибка удаления: {ex.Message}");
                            Console.ResetColor();
                        }
                    }
                }
                else
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("\nНевозможно удалить - путь к приложению не найден");
                    Console.ResetColor();
                }
            }

            Console.WriteLine("\nНажмите любую клавишу...");
            Console.ReadKey();
            Console.Clear();
        }

        static void SaveData()
        {
            try
            {
                string path = "app_usage.json";
                var data = _apps.Select(x => new
                {
                    x.Key,
                    x.Value.Name,
                    x.Value.Path,
                    TotalTimeTicks = x.Value.TotalTime.Ticks,
                    x.Value.LastUsed
                }).ToList();

                string json = System.Text.Json.JsonSerializer.Serialize(data);
                File.WriteAllText(path, json);
            }
            catch { }
        }

        static void LoadData()
        {
            try
            {
                string path = "app_usage.json";
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    var data = System.Text.Json.JsonSerializer.Deserialize<List<AppData>>(json);

                    foreach (var item in data)
                    {
                        _apps[item.Key] = new AppInfo
                        {
                            Name = item.Name,
                            Path = item.Path,
                            TotalTime = TimeSpan.FromTicks(item.TotalTimeTicks),
                            LastUsed = item.LastUsed
                        };
                    }
                }
            }
            catch { }
        }

        class AppInfo
        {
            public string Name { get; set; }
            public string Path { get; set; }
            public TimeSpan TotalTime { get; set; }
            public DateTime LastUsed { get; set; }
        }

        class AppData
        {
            public string Key { get; set; }
            public string Name { get; set; }
            public string Path { get; set; }
            public long TotalTimeTicks { get; set; }
            public DateTime LastUsed { get; set; }
        }
    }
}