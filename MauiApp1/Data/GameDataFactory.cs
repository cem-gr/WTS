using WTS.Models;

namespace WTS.Data;

public static class GameDataFactory
{
    private sealed record NamedWorker(string FullName, bool IsFemale);
    private sealed record WorkerCountryPool(string Name, string Flag, int Percentage, NamedWorker[] Featured, string[] FemaleNames, string[] MaleNames, string[] MiddleNames, string[] Surnames);

    public static IReadOnlyList<SecurityContract> CreateContracts() =>
        new List<SecurityContract>
        {
            new() { Title = "Siber Güvenlik Denetimi", Category = "Penetrasyon Testi", ClientName = "Kuzey Teknoloji", Difficulty = 3, BaseSuccessChance = 0.82, TotalGameHours = 8, RequiredWorkers = 2, RewardMoney = 12000 },
            new() { Title = "Ağ Altyapısı İzolasyonu", Category = "Network", ClientName = "Anadolu Finans", Difficulty = 5, BaseSuccessChance = 0.72, TotalGameHours = 14, RequiredWorkers = 3, RewardMoney = 24000 },
            new() { Title = "Incident Response", Category = "Olay Müdahalesi", ClientName = "Vega Sağlık", Difficulty = 7, BaseSuccessChance = 0.62, TotalGameHours = 20, RequiredWorkers = 4, RewardMoney = 42000 }
        };

    public static IReadOnlyList<CtfVenue> CreateCtfVenues() =>
        new List<CtfVenue>
        {
            new() { Tier = 1, Name = "Kadıköy Bodrum Kafe", Country = "TR", UnlockLevel = 1, PrizeMoney = 8000, RequiredScoreForFirstPlace = 300, RecommendedTeamScore = 300 },
            new() { Tier = 2, Name = "ODTÜ Siber Arena", Country = "TR", UnlockLevel = 3, PrizeMoney = 12000, RequiredScoreForFirstPlace = 600, RecommendedTeamScore = 600 },
            new() { Tier = 3, Name = "İstanbul TurkNet Grid", Country = "TR", UnlockLevel = 5, PrizeMoney = 18000, RequiredScoreForFirstPlace = 1200, RecommendedTeamScore = 1200 },
            new() { Tier = 4, Name = "Amsterdam Cyber Cup", Country = "NL", UnlockLevel = 7, PrizeMoney = 26000, RequiredScoreForFirstPlace = 2400, RecommendedTeamScore = 2400 },
            new() { Tier = 5, Name = "Berlin Red Team League", Country = "DE", UnlockLevel = 9, PrizeMoney = 38000, RequiredScoreForFirstPlace = 4800, RecommendedTeamScore = 4800 },
            new() { Tier = 6, Name = "Paris Zero Trust Open", Country = "FR", UnlockLevel = 12, PrizeMoney = 55000, RequiredScoreForFirstPlace = 9600, RecommendedTeamScore = 9600 },
            new() { Tier = 7, Name = "Moskova Crypto Arena", Country = "RU", UnlockLevel = 15, PrizeMoney = 80000, RequiredScoreForFirstPlace = 19200, RecommendedTeamScore = 19200 },
            new() { Tier = 8, Name = "Silikon Vadisi DEFCON Grid", Country = "US", UnlockLevel = 18, PrizeMoney = 115000, RequiredScoreForFirstPlace = 38400, RecommendedTeamScore = 38400 },
            new() { Tier = 9, Name = "Tokyo Neon Capture", Country = "JP", UnlockLevel = 22, PrizeMoney = 165000, RequiredScoreForFirstPlace = 76800, RecommendedTeamScore = 76800 },
            new() { Tier = 10, Name = "Las Vegas DEF-X Dünya Finali", Country = "US", UnlockLevel = 25, PrizeMoney = 250000, RequiredScoreForFirstPlace = 153600, RecommendedTeamScore = 153600 }
        };

    public static IReadOnlyList<WorkerProfile> CreateWorkerCandidatePool()
    {
        WorkerCountryPool[] countries =
        [
            new("Türkiye", "TR", 20,
                [N("Kerem Alp Yılmaz", false), N("Demir Kaan Kaya", false), N("Emirhan Çelik", false), N("Burak Özdemir", false), N("Oğuz Arslan", false), N("Zeynep Naz Aydın", true), N("Defne Su Şahin", true), N("Elif Nur Koç", true), N("Selin Yıldız", true), N("İrem Aksoy", true)],
                Split("Zeynep|Defne|Elif|Selin|İrem|Ece|Merve|Aslı|Naz|Su|Duru|Ceren"), Split("Kerem|Demir|Emirhan|Burak|Oğuz|Kaan|Alp|Can|Eren|Mert|Arda|Deniz"), Split("Alp|Kaan|Emir|Can|Efe|Mert|Naz|Su|Nur|Eylül|Ada|Ece"), Split("Yılmaz|Kaya|Çelik|Özdemir|Arslan|Aydın|Şahin|Koç|Yıldız|Aksoy|Demir|Öztürk")),
            new("Azerbaycan", "AZ", 10,
                [N("Tural Rəşad Əliyev", false), N("Elvin Məmmədov", false), N("Kamran Həsənov", false), N("Aysel Nur Quliyeva", true), N("Leyla Günel İsmayılova", true)],
                Split("Aysel|Leyla|Günel|Nigar|Lale|Sevda|Nərmin|Aynur"), Split("Tural|Elvin|Kamran|Rəşad|Murad|Emin|Orxan|Rauf"), Split("Rəşad|Nur|Günel|Əli|Aydın|Elçin|Ramil|Samir"), Split("Əliyev|Məmmədov|Həsənov|Quliyev|İsmayılov|Hüseynov|Rzayev|Əhmədov")),
            new("Almanya", "DE", 5,
                [N("Lukas Paul Weber", false), N("Felix Schneider", false), N("Hannah Müller", true)],
                Split("Hannah|Mia|Emma|Lena|Clara|Sophie|Lea|Mila"), Split("Lukas|Felix|Noah|Leon|Paul|Finn|Jonas|Elias"), Split("Paul|Marie|Sophie|Anna|Lukas|Max|Johann|Emil"), Split("Weber|Schneider|Müller|Fischer|Meyer|Wagner|Becker|Hoffmann")),
            new("İtalya", "IT", 5,
                [N("Matteo Luca Rossi", false), N("Sofia Chiara Bianchi", true), N("Giulia Romano", true)],
                Split("Sofia|Giulia|Chiara|Aurora|Alice|Emma|Beatrice|Ginevra"), Split("Matteo|Luca|Leonardo|Francesco|Alessandro|Lorenzo|Andrea|Tommaso"), Split("Luca|Chiara|Maria|Giuseppe|Marco|Paolo|Elena|Giovanni"), Split("Rossi|Bianchi|Romano|Ferrari|Esposito|Ricci|Marino|Greco")),
            new("ABD", "US", 5,
                [N("Ethan Cole Carter", false), N("Mason Brooks", false), N("Chloe Parker", true)],
                Split("Chloe|Olivia|Emma|Ava|Sophia|Mia|Amelia|Harper"), Split("Ethan|Mason|Liam|Noah|Oliver|Elijah|James|Lucas"), Split("Cole|Brooks|James|Lee|Ray|Morgan|Taylor|Jordan"), Split("Carter|Parker|Smith|Johnson|Williams|Brown|Miller|Davis")),
            new("İngiltere", "GB", 5,
                [N("Oliver James Bennett", false), N("Amelia Rose Clarke", true), N("Charlotte Davies", true)],
                Split("Amelia|Rose|Charlotte|Isla|Lily|Emily|Freya|Grace"), Split("Oliver|James|George|Arthur|Harry|Leo|Jack|Charlie"), Split("James|Rose|Anne|Elizabeth|Thomas|Edward|John|William"), Split("Bennett|Clarke|Davies|Smith|Jones|Taylor|Brown|Wilson")),
            new("Rusya", "RU", 5,
                [N("Dmitry Ivanovich Volkov", false), N("Ivan Petrov", false), N("Anastasia Morozova", true)],
                Split("Anastasia|Anna|Daria|Ekaterina|Irina|Maria|Olga|Sofia"), Split("Dmitry|Ivan|Alexei|Mikhail|Nikolai|Pavel|Sergei|Yuri"), Split("Ivanovich|Alexandrovich|Sergeevich|Mikhailovich|Pavlovich|Dmitrievich|Andreevich|Nikolaevich"), Split("Volkov|Petrov|Morozova|Ivanov|Smirnov|Kuznetsov|Sokolov|Lebedev")),
            new("Meksika", "MX", 5,
                [N("Diego Alejandro Morales", false), N("Camila Sofía Hernández", true), N("Valeria Cruz", true)],
                Split("Camila|Sofía|Valeria|Regina|Ximena|María|Renata|Daniela"), Split("Diego|Alejandro|Santiago|Mateo|Sebastián|Leonardo|Matías|Emiliano"), Split("Alejandro|Sofía|José|Luis|María|Isabel|Andrés|Gabriel"), Split("Morales|Hernández|Cruz|García|Martínez|López|González|Pérez")),
            new("Japonya", "JP", 5,
                [N("Ren Takahashi", false), N("Yui Haruka Sato", true), N("Aoi Nakamura", true)],
                Split("Yui|Haruka|Aoi|Sakura|Hina|Rin|Mio|Akari"), Split("Ren|Haruto|Sota|Yuto|Haruki|Minato|Riku|Kaito"), Split("Haruka|Yuki|Aiko|Hiro|Kenji|Sora|Akira|Naoki"), Split("Takahashi|Sato|Nakamura|Suzuki|Tanaka|Watanabe|Ito|Yamamoto")),
            new("Birleşik Krallık", "UK", 5,
                [N("Callum Fraser MacLeod", false), N("Freya Evans", true)],
                Split("Freya|Isla|Skye|Iona|Ailsa|Eilidh|Catriona|Mairi"), Split("Callum|Fraser|Alistair|Ewan|Hamish|Finlay|Rory|Lachlan"), Split("Fraser|James|Anne|Rose|John|George|Alexander|Douglas"), Split("MacLeod|Evans|Campbell|Stewart|Morrison|Reid|Fraser|MacDonald")),
            new("Hollanda", "NL", 5,
                [N("Bram Pieter Bakker", false), N("Lotte Visser", true)],
                Split("Lotte|Emma|Julia|Tess|Sanne|Eva|Noor|Fleur"), Split("Bram|Pieter|Daan|Sem|Lucas|Milan|Levi|Finn"), Split("Pieter|Jan|Marie|Anne|Johan|Willem|Lotte|Noor"), Split("Bakker|Visser|de Jong|Jansen|de Vries|van den Berg|Smit|Meijer")),
            new("Yunanistan", "GR", 5,
                [N("Nikos Georgios Papadopoulos", false), N("Elena Nikolaou", true)],
                Split("Elena|Maria|Sofia|Eleni|Katerina|Dimitra|Iris|Niki"), Split("Nikos|Georgios|Dimitris|Theodoros|Yannis|Kostas|Andreas|Alexandros"), Split("Georgios|Nikos|Maria|Eleni|Dimitris|Ioannis|Kostas|Sofia"), Split("Papadopoulos|Nikolaou|Papadakis|Georgiou|Dimitriou|Pappas|Vasilakis|Economou")),
            new("Polonya", "PL", 5,
                [N("Jakub Kowalski", false), N("Zuzanna Maria Nowak", true)],
                Split("Zuzanna|Maria|Julia|Zofia|Hanna|Alicja|Maja|Oliwia"), Split("Jakub|Antoni|Jan|Aleksander|Franciszek|Szymon|Filip|Mikołaj"), Split("Maria|Anna|Jan|Piotr|Tomasz|Adam|Kacper|Zofia"), Split("Kowalski|Nowak|Wiśniewski|Wójcik|Kowalczyk|Kamiński|Lewandowski|Zieliński")),
            new("Arjantin", "AR", 5,
                [N("Lionel Andrés Messi", false), N("Lucía Fernández", true)],
                Split("Lucía|Valentina|Sofía|Martina|Catalina|Jazmín|Camila|Emma"), Split("Lionel|Mateo|Thiago|Benjamín|Joaquín|Tomás|Agustín|Nicolás"), Split("Andrés|Lucía|María|José|Alejandro|Sofía|Julián|Emilia"), Split("Fernández|Messi|González|Rodríguez|López|Martínez|Pérez|Gómez")),
            new("Küba", "CU", 5,
                [N("Carlos Eduardo Reyes", false), N("Daniela Pérez", true)],
                Split("Daniela|Sofía|Camila|Valeria|Lucía|María|Isabel|Carolina"), Split("Carlos|Eduardo|Alejandro|José|Luis|Miguel|Rafael|Daniel"), Split("Eduardo|José|María|Isabel|Antonio|Rafael|Luis|Carmen"), Split("Reyes|Pérez|Rodríguez|García|Hernández|López|Díaz|Martínez")),
            new("İran", "IR", 5,
                [N("Kian Karimi", false), N("Tara Shirin Rahimi", true)],
                Split("Tara|Shirin|Ava|Nika|Sara|Yasmin|Mina|Parisa"), Split("Kian|Arman|Amir|Dariush|Navid|Reza|Soroush|Arash"), Split("Shirin|Reza|Ali|Sina|Nima|Farid|Darya|Kian"), Split("Karimi|Rahimi|Hosseini|Ahmadi|Mohammadi|Jafari|Moradi|Ebrahimi"))
        ];

        var candidates = new List<WorkerProfile>(400);
        var uniqueNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int nextId = 1;
        int fixedAvatarIndex = 0;

        foreach (WorkerCountryPool country in countries)
        {
            int targetCount = country.Percentage * 4;
            int countryCount = 0;

            foreach (NamedWorker featured in country.Featured)
            {
                if (!uniqueNames.Add(featured.FullName))
                    continue;

                int avatarIndex = fixedAvatarIndex++ % 32;
                bool isMessi = featured.FullName == "Lionel Andrés Messi";
                int row = isMessi ? 3 : avatarIndex / 8;
                int column = isMessi ? 3 : avatarIndex % 8;
                string avatarAsset = $"worker_portrait_{row:00}_{column:00}.png";
                candidates.Add(CreateWorker(nextId++, country, featured.FullName, row, column, avatarAsset, featured.IsFemale, isMessi ? 5 : Random.Shared.Next(1, 6)));
                countryCount++;
            }

            while (countryCount < targetCount)
            {
                bool isFemale = Random.Shared.Next(2) == 0;
                string firstName = isFemale
                    ? country.FemaleNames[Random.Shared.Next(country.FemaleNames.Length)]
                    : country.MaleNames[Random.Shared.Next(country.MaleNames.Length)];
                string middleName = country.MiddleNames[Random.Shared.Next(country.MiddleNames.Length)];
                string surname = country.Surnames[Random.Shared.Next(country.Surnames.Length)];
                string fullName = $"{firstName} {middleName} {surname}";
                if (!uniqueNames.Add(fullName))
                    continue;

                int randomRow = Random.Shared.Next(4);
                int randomColumn = Random.Shared.Next(8);
                string randomAvatarAsset = $"worker_portrait_{randomRow:00}_{randomColumn:00}.png";
                candidates.Add(CreateWorker(
                    nextId++,
                    country,
                    fullName,
                    randomRow,
                    randomColumn,
                    randomAvatarAsset,
                    isFemale,
                    Random.Shared.Next(1, 6)));
                countryCount++;
            }
        }

        return candidates;
    }

    private static WorkerProfile CreateWorker(int id, WorkerCountryPool country, string fullName, int avatarRow, int avatarCol, string avatarAsset, bool isFemale, int stars)
    {
        double lowStarMultiplier = stars <= 3 ? 2 : 1;
        return new WorkerProfile
        {
            Id = id,
            FullName = fullName,
            RoleTitle = Random.Shared.Next(4) switch
            {
                0 => "SOC Analisti",
                1 => "Penetrasyon Uzmanı",
                2 => "Incident Responder",
                _ => "Cloud Security Engineer"
            },
            Flag = country.Flag,
            IsFemale = isFemale,
            Stars = stars,
            Level = stars,
            SkillPower = stars * 12 * lowStarMultiplier,
            HireCost = 1500 * stars * lowStarMultiplier,
            DailySalary = 180 * stars * lowStarMultiplier,
            AvatarRow = avatarRow,
            AvatarCol = avatarCol,
            AvatarAsset = avatarAsset
        };
    }

    private static NamedWorker N(string fullName, bool isFemale) => new(fullName, isFemale);
    private static string[] Split(string values) => values.Split('|');

    public static IReadOnlyList<SoftwareProduct> CreateSoftwareCatalog() =>
        new List<SoftwareProduct>
        {
            new() { Name = "WTS Sentinel", Category = "Endpoint", Version = 1, CurrentDailyIncome = 900, NextUpgradeCost = 75000 },
            new() { Name = "WTS CloudGuard", Category = "Cloud Security", Version = 1, CurrentDailyIncome = 1500, NextUpgradeCost = 135000 },
            new() { Name = "WTS ThreatEye", Category = "SIEM", Version = 1, CurrentDailyIncome = 2600, NextUpgradeCost = 240000 }
        };
}
