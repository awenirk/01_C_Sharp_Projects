using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

try
{
    new FinanceApp().Run();
}
catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
{
    Console.WriteLine($"\nНе вдалося прочитати або зберегти дані: {exception.Message}");
}

internal sealed class FinanceApp
{
    private static readonly string[] IncomeCategories = ["Зарплата", "Бізнес", "Подарунок", "Інше"];
    private static readonly string[] ExpenseCategories = ["Їжа", "Транспорт", "Житло", "Здоров'я", "Розваги", "Інше"];
    private readonly FinanceStore _store = new();
    private FinanceData _data = new();
    private UserAccount? _currentUser;

    public void Run()
    {
        _data = _store.Load();
        while (_currentUser is null)
        {
            ShowWelcomeMenu();
        }

        ShowMainMenu();
    }

    private void ShowWelcomeMenu()
    {
        DrawTitle("ОБЛІК ФІНАНСІВ");
        Console.WriteLine("  1. Увійти");
        Console.WriteLine("  2. Зареєструватися");
        Console.WriteLine("  0. Вийти");
        Console.WriteLine();

        switch (ReadChoice("Ваш вибір: ", 0, 2))
        {
            case 1:
                Login();
                break;
            case 2:
                Register();
                break;
            case 0:
                Environment.Exit(0);
                break;
        }
    }

    private void ShowMainMenu()
    {
        while (_currentUser is not null)
        {
            DrawTitle($"ФІНАНСИ | {_currentUser.Username}");
            Console.WriteLine("  1. Додати дохід");
            Console.WriteLine("  2. Додати витрату");
            Console.WriteLine("  3. Переглянути баланс");
            Console.WriteLine("  4. Історія операцій");
            Console.WriteLine("  5. Вийти з акаунта");
            Console.WriteLine("  0. Завершити роботу");
            Console.WriteLine();

            switch (ReadChoice("Ваш вибір: ", 0, 5))
            {
                case 1:
                    AddTransaction(isIncome: true);
                    break;
                case 2:
                    AddTransaction(isIncome: false);
                    break;
                case 3:
                    ShowBalances();
                    break;
                case 4:
                    ShowTransactions();
                    break;
                case 5:
                    _currentUser = null;
                    break;
                case 0:
                    Environment.Exit(0);
                    break;
            }
        }
    }

    private void Register()
    {
        DrawTitle("РЕЄСТРАЦІЯ");
        var username = ReadRequired("Ім'я користувача: ").Trim();
        if (_data.Users.Any(user => string.Equals(user.Username, username, StringComparison.OrdinalIgnoreCase)))
        {
            Console.WriteLine("Користувач із таким ім'ям уже існує.");
            Pause();
            return;
        }

        if (username.Length < 3 || username.Length > 30)
        {
            Console.WriteLine("Ім'я має містити від 3 до 30 символів.");
            Pause();
            return;
        }

        var password = ReadPassword("Пароль (не менше 8 символів): ");
        if (password.Length < 8)
        {
            Console.WriteLine("Пароль має містити щонайменше 8 символів.");
            Pause();
            return;
        }

        var salt = RandomNumberGenerator.GetBytes(16);
        var user = new UserAccount
        {
            Username = username,
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = Convert.ToBase64String(HashPassword(password, salt))
        };
        _data.Users.Add(user);
        _store.Save(_data);
        _currentUser = user;
        Console.WriteLine("Акаунт створено. Вітаємо!");
    }

    private void Login()
    {
        DrawTitle("ВХІД");
        var username = ReadRequired("Ім'я користувача: ").Trim();
        var user = _data.Users.FirstOrDefault(account =>
            string.Equals(account.Username, username, StringComparison.OrdinalIgnoreCase));
        var password = ReadPassword("Пароль: ");

        if (user is null || !VerifyPassword(user, password))
        {
            Console.WriteLine("Неправильне ім'я користувача або пароль.");
            Pause();
            return;
        }

        _currentUser = user;
        Console.WriteLine($"Вітаємо, {user.Username}!");
    }

    private void AddTransaction(bool isIncome)
    {
        var categories = isIncome ? IncomeCategories : ExpenseCategories;
        DrawTitle(isIncome ? "НОВИЙ ДОХІД" : "НОВА ВИТРАТА");
        for (var index = 0; index < categories.Length; index++)
        {
            Console.WriteLine($"  {index + 1}. {categories[index]}");
        }

        var categoryChoice = ReadChoice("Категорія: ", 1, categories.Length);
        Console.WriteLine("  1. UAH (гривня)");
        Console.WriteLine("  2. USD (долар США)");
        var currency = ReadChoice("Валюта: ", 1, 2) == 1 ? "UAH" : "USD";
        var amount = ReadAmount("Сума: ");

        _currentUser!.Transactions.Add(new FinanceTransaction
        {
            Type = isIncome ? "Дохід" : "Витрата",
            Category = categories[categoryChoice - 1],
            Currency = currency,
            Amount = amount,
            Date = DateTime.Now
        });
        _store.Save(_data);
        Console.WriteLine("Операцію збережено.");
        Pause();
    }

    private void ShowBalances()
    {
        DrawTitle("БАЛАНС");
        Console.WriteLine("+-------+----------------+");
        Console.WriteLine("| Валюта| Баланс         |");
        Console.WriteLine("+-------+----------------+");

        foreach (var currency in new[] { "UAH", "USD" })
        {
            var balance = _currentUser!.Transactions
                .Where(transaction => transaction.Currency == currency)
                .Sum(transaction => transaction.Type == "Дохід" ? transaction.Amount : -transaction.Amount);
            Console.WriteLine($"| {currency,-5} | {balance,14:N2} |");
        }

        Console.WriteLine("+-------+----------------+");
        Pause();
    }

    private void ShowTransactions()
    {
        DrawTitle("ІСТОРІЯ ОПЕРАЦІЙ");
        var transactions = _currentUser!.Transactions.OrderByDescending(transaction => transaction.Date).ToList();
        if (transactions.Count == 0)
        {
            Console.WriteLine("Операцій поки немає.");
            Pause();
            return;
        }

        Console.WriteLine("+------------+----------+----------------+----------+--------------+");
        Console.WriteLine("| Дата       | Тип      | Категорія      | Валюта   | Сума         |");
        Console.WriteLine("+------------+----------+----------------+----------+--------------+");
        foreach (var transaction in transactions)
        {
            var signedAmount = transaction.Type == "Дохід" ? $"+{transaction.Amount:N2}" : $"-{transaction.Amount:N2}";
            Console.WriteLine($"| {transaction.Date:dd.MM.yyyy} | {transaction.Type,-8} | {transaction.Category,-14} | {transaction.Currency,-8} | {signedAmount,12} |");
        }

        Console.WriteLine("+------------+----------+----------------+----------+--------------+");
        Pause();
    }

    private static void DrawTitle(string title)
    {
        Console.WriteLine();
        Console.WriteLine("+------------------------------------------+");
        Console.WriteLine($"| {title,-40} |");
        Console.WriteLine("+------------------------------------------+");
    }

    private static int ReadChoice(string prompt, int minimum, int maximum)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out var choice) && choice >= minimum && choice <= maximum)
            {
                return choice;
            }

            Console.WriteLine($"Введіть число від {minimum} до {maximum}.");
        }
    }

    private static decimal ReadAmount(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var input = Console.ReadLine();
            if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount) && amount > 0)
            {
                return amount;
            }

            if (decimal.TryParse(input, NumberStyles.Number, CultureInfo.InvariantCulture, out amount) && amount > 0)
            {
                return amount;
            }

            Console.WriteLine("Введіть коректну суму, більшу за нуль.");
        }
    }

    private static string ReadRequired(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            var value = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }

            Console.WriteLine("Поле не може бути порожнім.");
        }
    }

    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? string.Empty;
        }

        var password = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return password.ToString();
            }

            if (key.Key == ConsoleKey.Backspace && password.Length > 0)
            {
                password.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }
    }

    private static byte[] HashPassword(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32);

    private static bool VerifyPassword(UserAccount user, string password)
    {
        try
        {
            var salt = Convert.FromBase64String(user.PasswordSalt);
            var expectedHash = Convert.FromBase64String(user.PasswordHash);
            return CryptographicOperations.FixedTimeEquals(HashPassword(password, salt), expectedHash);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static void Pause()
    {
        Console.WriteLine();
        Console.Write("Натисніть Enter, щоб продовжити...");
        Console.ReadLine();
    }
}

internal sealed class FinanceStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FinanceTracker", "data.json");

    public FinanceData Load()
    {
        if (!File.Exists(_filePath))
        {
            return new FinanceData();
        }

        var json = File.ReadAllText(_filePath);
        return JsonSerializer.Deserialize<FinanceData>(json)
            ?? throw new InvalidDataException("Файл даних порожній або має неправильний формат.");
    }

    public void Save(FinanceData data)
    {
        var directory = Path.GetDirectoryName(_filePath)
            ?? throw new InvalidOperationException("Не вдалося визначити папку для файлу даних.");
        Directory.CreateDirectory(directory);
        File.WriteAllText(_filePath, JsonSerializer.Serialize(data, JsonOptions));
    }
}

internal sealed class FinanceData
{
    public List<UserAccount> Users { get; set; } = [];
}

internal sealed class UserAccount
{
    public string Username { get; set; } = string.Empty;
    public string PasswordSalt { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public List<FinanceTransaction> Transactions { get; set; } = [];
}

internal sealed class FinanceTransaction
{
    public string Type { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; }
}

