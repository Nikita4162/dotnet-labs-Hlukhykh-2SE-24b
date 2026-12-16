using System;
using System.Collections.Generic;
using System.Globalization;

namespace Pz3_.Net
{
    enum ShipmentStatus
    {
        Created,
        InTransit,
        Arrived,
        Received
    }

    interface IShipment
    {
        string TrackingNumber { get; }
        decimal WeightKg { get; }
        ShipmentStatus Status { get; set; }
    }

    class Parcel : IShipment
    {
        public string TrackingNumber { get; }
        public string Recipient { get; }
        public decimal WeightKg { get; }
        public ShipmentStatus Status { get; set; }

        public Parcel(string trackingNumber, string recipient, decimal weightKg)
        {
            if (string.IsNullOrWhiteSpace(trackingNumber))
            {
                throw new ArgumentException("Номер посилки не може бути порожнім.");
            }

            if (string.IsNullOrWhiteSpace(recipient))
            {
                throw new ArgumentException("Ім'я одержувача не може бути порожнім.");
            }

            if (weightKg <= 0)
            {
                throw new ArgumentException("Вага має бути більшою за 0.");
            }

            TrackingNumber = trackingNumber.Trim();
            Recipient = recipient.Trim();
            WeightKg = weightKg;
            Status = ShipmentStatus.Created;
        }
    }

    class StatusChangedEventArgs<T> : EventArgs
    {
        public T Item { get; }
        public ShipmentStatus OldStatus { get; }
        public ShipmentStatus NewStatus { get; }

        public StatusChangedEventArgs(T item, ShipmentStatus oldStatus, ShipmentStatus newStatus)
        {
            Item = item;
            OldStatus = oldStatus;
            NewStatus = newStatus;
        }
    }

    class Tracker<T> where T : class, IShipment
    {
        private readonly List<T> _items = new();
        private Func<T, decimal>? _tariff;

        public event EventHandler<StatusChangedEventArgs<T>>? StatusChanged;

        public int Count => _items.Count;

        public void Add(T item)
        {
            ArgumentNullException.ThrowIfNull(item);
            _items.Add(item);
        }

        public T? Find(string trackingNumber)
        {
            if (string.IsNullOrWhiteSpace(trackingNumber))
            {
                return null;
            }

            string normalized = trackingNumber.Trim();

            foreach (T item in _items)
            {
                if (string.Equals(item.TrackingNumber, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }
            }

            return null;
        }

        public bool AdvanceStatus(string trackingNumber)
        {
            T? item = Find(trackingNumber);

            if (item == null || item.Status == ShipmentStatus.Received)
            {
                return false;
            }

            ShipmentStatus oldStatus = item.Status;
            ShipmentStatus newStatus = (ShipmentStatus)((int)item.Status + 1);
            item.Status = newStatus;

            OnStatusChanged(new StatusChangedEventArgs<T>(item, oldStatus, newStatus));
            return true;
        }

        public decimal GetCost(T item) => _tariff?.Invoke(item) ?? item.WeightKg * 40m;

        public void ForEach(Action<T> action)
        {
            foreach (T item in _items)
            {
                action(item);
            }
        }

        public void SetTariff(Func<T, decimal>? tariff) => _tariff = tariff;

        protected virtual void OnStatusChanged(StatusChangedEventArgs<T> e) => StatusChanged?.Invoke(this, e);
    }

    class Program
    {
        static void Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.InputEncoding = System.Text.Encoding.UTF8;

            var tracker = new Tracker<Parcel>();
            tracker.Add(new Parcel("UA-1001", "Олена", 2m));
            tracker.Add(new Parcel("UA-1002", "Андрій", 5.5m));
            tracker.Add(new Parcel("UA-1003", "Марія", 1.2m));

            var history = new List<string>();
            string currentTariffName = "стандартний";

            tracker.StatusChanged += SendSmsNotification;
            tracker.StatusChanged += (sender, e) =>
                history.Add($"{DateTime.Now:HH:mm:ss} | {e.Item.TrackingNumber} ({e.Item.Recipient}): {e.OldStatus} -> {e.NewStatus}");

            bool isRunning = true;

            while (isRunning)
            {
                Console.WriteLine("\n=== Відстеження посилок ===");
                Console.WriteLine("1. Додати посилку");
                Console.WriteLine("2. Показати посилки");
                Console.WriteLine("3. Оновити статус посилки");
                Console.WriteLine("4. Обрати тариф");
                Console.WriteLine("5. Показати історію статусів");
                Console.WriteLine("0. Вихід");

                int choice = ReadInt("Ваш вибір: ", 0, 5);

                switch (choice)
                {
                    case 1:
                        HandleAdd(tracker);
                        break;
                    case 2:
                        HandleShowAll(tracker, currentTariffName);
                        break;
                    case 3:
                        HandleAdvanceStatus(tracker);
                        break;
                    case 4:
                        currentTariffName = HandleChooseTariff(tracker);
                        break;
                    case 5:
                        HandleShowHistory(history);
                        break;
                    case 0:
                        isRunning = false;
                        break;
                }
            }

            Console.WriteLine($"Роботу завершено. Змін статусів за сеанс: {history.Count}.");
        }

        static void SendSmsNotification(object? sender, StatusChangedEventArgs<Parcel> e)
        {
            string statusText = e.NewStatus switch
            {
                ShipmentStatus.InTransit => "у дорозі",
                ShipmentStatus.Arrived => "прибула до відділення",
                ShipmentStatus.Received => "отримана",
                _ => "створена"
            };

            Console.ForegroundColor = ConsoleColor.Cyan;

            if (e.NewStatus == ShipmentStatus.Arrived && sender is Tracker<Parcel> currentTracker)
            {
                int pickupCode = Random.Shared.Next(1000, 10000);
                decimal cost = currentTracker.GetCost(e.Item);
                Console.WriteLine($"SMS (одержувач: {e.Item.Recipient}): посилка {e.Item.TrackingNumber} {statusText}. До сплати: {cost:0.##} грн. Код отримання: {pickupCode}");
            }
            else
            {
                Console.WriteLine($"SMS (одержувач: {e.Item.Recipient}): посилка {e.Item.TrackingNumber} {statusText}");
            }

            Console.ResetColor();
        }

        static void HandleAdd(Tracker<Parcel> tracker)
        {
            string trackingNumber = ReadNonEmpty("Номер посилки: ");

            if (tracker.Find(trackingNumber) != null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Помилка: посилка з таким номером вже існує.");
                Console.ResetColor();
                return;
            }

            string recipient = ReadNonEmpty("Одержувач: ");
            decimal weight = ReadPositiveDecimal("Вага (кг): ");

            tracker.Add(new Parcel(trackingNumber, recipient, weight));

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Посилку {trackingNumber} успішно додано.");
            Console.ResetColor();
        }

        static void HandleShowAll(Tracker<Parcel> tracker, string currentTariffName)
        {
            if (tracker.Count == 0)
            {
                Console.WriteLine("Немає посилок.");
                return;
            }

            Console.WriteLine($"\nПосилки (тариф: {currentTariffName}):");
            tracker.ForEach(p =>
                Console.WriteLine($"{p.TrackingNumber}: {p.Status}, {p.WeightKg:0.##} кг, {tracker.GetCost(p):0.##} грн (одержувач: {p.Recipient})"));
        }

        static void HandleAdvanceStatus(Tracker<Parcel> tracker)
        {
            if (tracker.Count == 0)
            {
                Console.WriteLine("Список посилок порожній.");
                return;
            }

            string trackingNumber = ReadNonEmpty("Введіть номер посилки: ");
            Parcel? parcel = tracker.Find(trackingNumber);

            if (parcel == null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Помилка: посилку з таким номером не знайдено.");
                Console.ResetColor();
                return;
            }

            if (parcel.Status == ShipmentStatus.Received)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"Посилка {parcel.TrackingNumber} вже отримана. Статус змінити неможливо.");
                Console.ResetColor();
                return;
            }

            tracker.AdvanceStatus(parcel.TrackingNumber);
        }

        static string HandleChooseTariff(Tracker<Parcel> tracker)
        {
            Console.WriteLine("\nОберіть тариф:");
            Console.WriteLine("0. Стандартний (вага * 40 грн)");
            Console.WriteLine("1. Фіксований (70 грн)");
            Console.WriteLine("2. Експрес (100 + вага * 60 грн)");
            Console.WriteLine("3. Акційний (вага * 40 * 0.8 грн)");

            switch (ReadInt("Тариф: ", 0, 3))
            {
                case 1:
                    tracker.SetTariff(p => 70m);
                    Console.WriteLine("Встановлено тариф: фіксований.");
                    return "фіксований";
                case 2:
                    tracker.SetTariff(p => 100 + p.WeightKg * 60);
                    Console.WriteLine("Встановлено тариф: експрес.");
                    return "експрес";
                case 3:
                    tracker.SetTariff(p => p.WeightKg * 40 * 0.8m);
                    Console.WriteLine("Встановлено тариф: акційний.");
                    return "акційний";
                default:
                    tracker.SetTariff(null);
                    Console.WriteLine("Встановлено тариф: стандартний.");
                    return "стандартний";
            }
        }

        static void HandleShowHistory(List<string> history)
        {
            if (history.Count == 0)
            {
                Console.WriteLine("Історія статусів порожня.");
                return;
            }

            Console.WriteLine("\nІсторія змін статусів:");
            history.ForEach(entry => Console.WriteLine(entry));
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

        static decimal ReadPositiveDecimal(string prompt)
        {
            while (true)
            {
                Console.Write(prompt);
                string? input = Console.ReadLine();

                if (input != null &&
                    decimal.TryParse(
                        input.Replace(',', '.'),
                        NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture,
                        out decimal value) &&
                    value > 0)
                {
                    return value;
                }

                Console.WriteLine("Некоректне значення. Введіть додатне число.");
            }
        }
    }
}