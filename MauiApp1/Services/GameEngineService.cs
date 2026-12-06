using System.Diagnostics;
using System.Text.Json;
using Microsoft.Maui.Storage;
using WTS.Data;
using WTS.Models;

namespace WTS.Services;

public sealed class GameEngineService
{
    public const int MaximumSoftwareVersion = 10;

    private readonly Random _random = new();
    private readonly List<WorkerProfile> _availableWorkerCandidates = GameDataFactory.CreateWorkerCandidatePool().ToList();
    private Timer? _timer;
    private long _lastTickTimestamp;
    private int _tickQueued;
    private bool _calendarInitialized;
    private DateTime _lastAutoSaveUtc = DateTime.UtcNow;
    private double _moneyTowardsNextExperience;
    private double _codingCharge;

    public double TimeAccelerationMultiplier { get; private set; } = 1;
    public bool IsUnlimitedMoneyAdminMode { get; private set; }

    private const double UnlimitedMoneyBalance = 999_999_999;

    private static readonly double[] ExperienceRequiredByLevel =
    [
        10, 100, 250, 500, 1_000, 2_000, 4_000, 8_000, 15_000, 30_000,
        45_000, 65_000, 90_000, 125_000, 175_000, 240_000, 325_000, 440_000, 580_000, 750_000,
        950_000, 1_200_000, 1_500_000, 1_850_000, 2_300_000, 2_800_000, 3_400_000, 4_100_000, 5_000_000, 6_000_000,
        7_200_000, 8_600_000, 10_200_000, 12_200_000, 14_500_000, 17_500_000, 21_000_000, 25_000_000, 30_000_000, 36_000_000,
        43_000_000, 51_000_000, 60_000_000, 72_000_000, 85_000_000, 100_000_000, 120_000_000, 145_000_000, 170_000_000, 200_000_000
    ];

    public GameState State { get; } = new();
    public DateTime GameDateTime { get; private set; }
    public IReadOnlyList<SecurityContract> AvailableContracts { get; private set; } = GameDataFactory.CreateContracts();
    public IReadOnlyList<SoftwareProduct> SoftwareCatalog { get; } = GameDataFactory.CreateSoftwareCatalog();
    public IReadOnlyList<CtfVenue> CtfVenues => GameDataFactory.CreateCtfVenues();
    public List<WorkerProfile> ScoutedCandidates { get; } = new();

    public event Action? StateUpdated;
    public event Action<string, string>? NotificationRaised;

    public void SetAdminTimeAcceleration(bool enabled)
    {
        TimeAccelerationMultiplier = enabled ? 1000 : 1;
    }

    public void SetUnlimitedMoneyAdminMode(bool enabled)
    {
        IsUnlimitedMoneyAdminMode = enabled;
        if (enabled)
            State.Money = UnlimitedMoneyBalance;

        StateUpdated?.Invoke();
    }

    public void StartEngine()
    {
        State.CtfVenues.Clear();
        foreach (var venue in CtfVenues)
            State.CtfVenues.Add(venue);

        if (!_calendarInitialized)
        {
            GameDateTime = DateTime.Now;
            State.Hour = GameDateTime.TimeOfDay.TotalHours;
            _calendarInitialized = true;
        }

        CompleteExpiredCtfMatch(0);

        if (_timer is not null)
            return;

        _lastTickTimestamp = Stopwatch.GetTimestamp();
        _timer = new Timer(QueueTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
    }

    private void QueueTick(object? state)
    {
        if (Interlocked.Exchange(ref _tickQueued, 1) != 0)
            return;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                Tick();
            }
            finally
            {
                Volatile.Write(ref _tickQueued, 0);
            }
        });
    }

    private void Tick()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsedSeconds = Math.Max(0, Stopwatch.GetElapsedTime(_lastTickTimestamp, now).TotalSeconds);
        _lastTickTimestamp = now;
        if (elapsedSeconds <= 0)
            return;

        double acceleratedElapsedSeconds = elapsedSeconds * TimeAccelerationMultiplier;
        const double realSecondsPerGameHour = 40;
        double elapsedGameHours = acceleratedElapsedSeconds / realSecondsPerGameHour;
        GameDateTime = GameDateTime.AddHours(elapsedGameHours);
        State.Hour += elapsedGameHours;
        while (State.Hour >= 24)
        {
            State.Hour -= 24;
            State.Day++;
            ProcessDailyEconomy();
        }

        State.CtfCooldownSeconds = Math.Max(0, State.CtfCooldownSeconds - acceleratedElapsedSeconds);

        if (State.IsTenXActive)
        {
            State.TenXRemainingRealSeconds = Math.Max(0, State.TenXRemainingRealSeconds - elapsedSeconds);
            if (State.TenXRemainingRealSeconds == 0)
            {
                State.IsTenXActive = false;
                State.TenXCooldownRealSeconds = 180;
            }
        }
        else if (State.TenXCooldownRealSeconds > 0)
        {
            State.TenXCooldownRealSeconds = Math.Max(0, State.TenXCooldownRealSeconds - elapsedSeconds);
        }

        State.RedAlertRemainingSeconds = Math.Max(0, State.RedAlertRemainingSeconds - elapsedSeconds);

        foreach (var operation in State.ActiveOperations.ToList())
        {
            operation.RemainingGameHours = Math.Max(0, operation.RemainingGameHours - elapsedGameHours);
            if (operation.RemainingGameHours == 0)
            {
                AddEarnedMoney(operation.RewardMoney);
                AddExperience(35);
                var assignedWorker = State.WorkerPool.FirstOrDefault(worker => worker.Id == operation.WorkerId);
                if (assignedWorker is not null)
                    assignedWorker.IsBusy = false;
                State.ActiveOperations.Remove(operation);
                NotificationRaised?.Invoke($"{operation.Title} tamamlandı. +{operation.RewardMoney:N0} ₺", "success");
            }
        }

        CompleteExpiredCtfMatch(acceleratedElapsedSeconds);

        if (State.AutoSaveEnabled && DateTime.UtcNow - _lastAutoSaveUtc >= TimeSpan.FromSeconds(30))
        {
            SaveGame("Otomatik");
            _lastAutoSaveUtc = DateTime.UtcNow;
        }

        StateUpdated?.Invoke();
    }

    private void ProcessDailyEconomy()
    {
        double salary = State.WorkerPool.Where(w => w.IsHired).Sum(w => w.DailySalary);
        double software = SoftwareCatalog.Sum(w => w.CurrentDailyIncome);
        AddEarnedMoney(software - salary);
    }

    private void AddEarnedMoney(double amount)
    {
        State.Money += amount;
        if (amount <= 0)
            return;

        _moneyTowardsNextExperience += amount;
        int earnedExperience = (int)(_moneyTowardsNextExperience / 100);
        if (earnedExperience <= 0)
            return;

        _moneyTowardsNextExperience %= 100;
        AddExperience(earnedExperience);
    }

    private void AddExperience(double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0)
            return;

        State.TotalExperience += amount;
        State.Upgrades.LegacyPoints += amount;
        State.CurrentXp += amount;
        while (State.PlayerLevel < 50)
        {
            double required = GetExperienceRequiredForNextLevel();
            if (State.CurrentXp < required)
                break;

            State.CurrentXp -= required;
            State.PlayerLevel++;
            NotificationRaised?.Invoke($"Seviye yükseltildi: SV {State.PlayerLevel}", "success");
        }
    }

    public double GetExperienceRequiredForNextLevel()
        => State.PlayerLevel >= 50 ? ExperienceRequiredByLevel[^1] : ExperienceRequiredByLevel[State.PlayerLevel - 1];

    public double PerformManualCodeClick()
    {
        double baseGain = 1 + State.Upgrades.CodingReflexLevel * 6 + (State.PlayerLevel - 1) * 2.5;
        double gained = baseGain * (State.IsTenXActive ? 10 : 1);
        AddEarnedMoney(gained);
        _codingCharge += State.IsTenXActive ? 8 : 2;

        if (!State.IsTenXActive && State.TenXCooldownRealSeconds <= 0 && _codingCharge >= 25)
        {
            State.IsTenXActive = true;
            State.TenXRemainingRealSeconds = 15;
            _codingCharge -= 25;
        }

        StateUpdated?.Invoke();
        return gained;
    }

    public void SearchWorkersWithHeadhunter(int tier, double cost)
    {
        if (_availableWorkerCandidates.Count == 0)
        {
            NotificationRaised?.Invoke("İşçi havuzunda yeni aday kalmadı.", "danger");
            return;
        }

        if (State.Money < cost)
        {
            NotificationRaised?.Invoke("Yetersiz bakiye.", "danger");
            return;
        }

        State.Money -= cost;
        ScoutedCandidates.Clear();
        int minimumStars = tier switch { 1 => 1, 2 => 2, 3 => 3, _ => 4 };
        var matchingCandidates = _availableWorkerCandidates
            .Where(candidate => tier == 4 ? candidate.Stars >= minimumStars : candidate.Stars == minimumStars)
            .ToList();
        if (matchingCandidates.Count == 0)
            matchingCandidates = _availableWorkerCandidates.ToList();

        int candidatesToOffer = Math.Min(3, matchingCandidates.Count);
        for (int i = 0; i < candidatesToOffer; i++)
        {
            int selectedIndex = Random.Shared.Next(matchingCandidates.Count);
            WorkerProfile candidate = matchingCandidates[selectedIndex];
            matchingCandidates.RemoveAt(selectedIndex);
            _availableWorkerCandidates.Remove(candidate);
            ScoutedCandidates.Add(candidate);
        }

        NotificationRaised?.Invoke(candidatesToOffer > 0 ? $"{candidatesToOffer} yeni uzman bulundu." : "İşçi havuzunda yeni aday kalmadı.", candidatesToOffer > 0 ? "success" : "danger");
        StateUpdated?.Invoke();
    }

    public void HireCandidate(WorkerProfile candidate)
    {
        if (State.Money < candidate.HireCost)
        {
            NotificationRaised?.Invoke("Yetersiz bakiye.", "danger");
            return;
        }

        State.Money -= candidate.HireCost;
        if (State.WorkerPool.Any(worker => worker.Id == candidate.Id))
        {
            NotificationRaised?.Invoke("Bu uzman zaten ekibe alınmış.", "danger");
            return;
        }

        candidate.IsHired = true;
        State.WorkerPool.Add(candidate);
        ScoutedCandidates.Remove(candidate);
        NotificationRaised?.Invoke($"{candidate.FullName} ekibe katıldı.", "success");
        StateUpdated?.Invoke();
    }

    public void StartOperation(SecurityContract contract, int workerId)
    {
        var worker = State.WorkerPool.FirstOrDefault(candidate => candidate.Id == workerId && candidate.IsHired && !candidate.IsBusy);
        if (worker is null)
        {
            NotificationRaised?.Invoke("Görev için müsait bir uzman seç.", "danger");
            return;
        }

        worker.IsBusy = true;
        State.ActiveOperations.Add(new ActiveOperation
        {
            Title = contract.Title,
            ClientName = contract.ClientName,
            WorkerId = worker.Id,
            WorkerName = worker.FullName,
            RemainingGameHours = contract.TotalGameHours,
            TotalGameHours = contract.TotalGameHours,
            RewardMoney = contract.RewardMoney
        });
        NotificationRaised?.Invoke($"{worker.FullName}, {contract.Title} görevine atandı.", "success");
        StateUpdated?.Invoke();
    }

    public void SetCtfWorkerSelected(int workerId, bool selected)
    {
        if (State.IsCtfMatchRunning)
            return;

        var worker = State.WorkerPool.FirstOrDefault(candidate => candidate.Id == workerId && candidate.IsHired && !candidate.IsBusy);
        if (worker is null)
            return;

        if (selected && !State.SelectedCtfWorkerIds.Contains(workerId))
            State.SelectedCtfWorkerIds.Add(workerId);
        else if (!selected)
            State.SelectedCtfWorkerIds.Remove(workerId);
    }

    public void StartCtfMatch(int tier, bool playerParticipates, IReadOnlyCollection<int> selectedWorkerIds)
    {
        var venue = State.CtfVenues.FirstOrDefault(v => v.Tier == tier);
        if (venue is null || State.IsCtfMatchRunning || venue.IsConquered)
            return;

        if (State.CtfCooldownSeconds > 0)
        {
            NotificationRaised?.Invoke("Yeni CTF maçı için bekleme süresi devam ediyor.", "danger");
            return;
        }

        if (State.PlayerLevel < venue.UnlockLevel)
        {
            NotificationRaised?.Invoke($"Bu arena için SV {venue.UnlockLevel} gerekli.", "danger");
            return;
        }

        var selectedWorkers = State.WorkerPool
            .Where(worker => selectedWorkerIds.Contains(worker.Id) && worker.IsHired && !worker.IsBusy)
            .ToList();
        if (!playerParticipates && selectedWorkers.Count == 0)
        {
            NotificationRaised?.Invoke("CTF için kendini veya en az bir müsait çalışanı seç.", "danger");
            return;
        }

        State.ActiveCtfWorkerIds.Clear();
        State.ActiveCtfWorkerIds.AddRange(selectedWorkers.Select(worker => worker.Id));
        foreach (var worker in selectedWorkers)
            worker.IsBusy = true;

        State.CtfPlayerParticipates = playerParticipates;
        State.IsCtfMatchRunning = true;
        State.ActiveCtfTier = tier;
        State.CtfRemainingGameHours = 6;
        State.CtfMatchRemainingSeconds = 240;
        NotificationRaised?.Invoke($"{venue.Name} CTF maçı başladı; seçilen ekip maçta.", "info");
        StateUpdated?.Invoke();
    }

    private void CompleteExpiredCtfMatch(double acceleratedElapsedSeconds)
    {
        if (!State.IsCtfMatchRunning)
            return;

        if (State.ActiveCtfTier is not int activeTier)
        {
            ReleaseCtfParticipants();
            NotificationRaised?.Invoke("CTF durumu düzeltildi: aktif arena bilgisi bulunamadı.", "danger");
            return;
        }

        State.CtfMatchRemainingSeconds = Math.Max(0, State.CtfMatchRemainingSeconds - acceleratedElapsedSeconds);
        State.CtfRemainingGameHours = State.CtfMatchRemainingSeconds / 40;
        if (State.CtfMatchRemainingSeconds <= 0)
            CompleteCtfMatch(activeTier, false);
    }

    private void CompleteCtfMatch(int tier, bool forceFirstPlace)
    {
        var venue = State.CtfVenues.FirstOrDefault(v => v.Tier == tier);
        if (venue is null)
        {
            ReleaseCtfParticipants();
            NotificationRaised?.Invoke("CTF tamamlanamadı: arena bulunamadı.", "danger");
            return;
        }

        var activeWorkers = State.WorkerPool
            .Where(worker => State.ActiveCtfWorkerIds.Contains(worker.Id))
            .ToList();
        double teamPower = CalculateCtfTeamPower(State.CtfPlayerParticipates, activeWorkers);
        int rank = forceFirstPlace ? 1 : CalculateCtfRank(teamPower, venue.RequiredScoreForFirstPlace);

        (double prizeShare, int xpReward) = rank switch
        {
            1 => (1.00, 50),
            2 => (0.50, 35),
            3 => (0.25, 25),
            <= 10 => (0.10, 15),
            <= 20 => (0.05, 10),
            <= 50 => (0.02, 5),
            _ => (0.01, 2)
        };
        double prizeMoney = venue.PrizeMoney * prizeShare;
        string participants = string.Join(", ",
            (State.CtfPlayerParticipates ? new[] { "Sen" } : Array.Empty<string>())
                .Concat(State.WorkerPool
                    .Where(worker => State.ActiveCtfWorkerIds.Contains(worker.Id))
                    .Select(worker => worker.FullName)));

        State.LastCtfRank = rank;
        State.CtfMatchHistory.Insert(0, new CtfMatchResult
        {
            Year = State.Year,
            Day = State.Day,
            VenueName = venue.Name,
            Rank = rank,
            Participants = participants,
            PrizeMoney = prizeMoney
        });

        venue.FirstPlaceWins = rank == 1 ? Math.Min(100, venue.FirstPlaceWins + 1) : venue.FirstPlaceWins;
        venue.IsConquered = venue.FirstPlaceWins >= 100;
        AddEarnedMoney(prizeMoney);
        AddExperience(xpReward);
        State.CtfCooldownSeconds = 240;
        NotificationRaised?.Invoke(
            $"CTF TAMAMLANDI: {venue.Name} — {rank}. sıra ödülü: +{prizeMoney:N0} ₺ ve +{xpReward} XP",
            rank == 1 ? "success" : "info");

        ReleaseCtfParticipants();
    }

    private void ReleaseCtfParticipants()
    {
        foreach (var worker in State.WorkerPool.Where(worker => State.ActiveCtfWorkerIds.Contains(worker.Id)))
            worker.IsBusy = false;

        State.ActiveCtfWorkerIds.Clear();
        State.SelectedCtfWorkerIds.Clear();
        State.CtfPlayerParticipates = true;
        State.IsCtfMatchRunning = false;
        State.ActiveCtfTier = null;
        State.CtfRemainingGameHours = 0;
        State.CtfMatchRemainingSeconds = 0;
    }

    public double CalculateCtfTeamPower(bool includePlayer, IReadOnlyCollection<WorkerProfile> workers)
        => CalculateCtfTeamPower(includePlayer, workers, applyRandomMultiplier: true);

    private double CalculateCtfTeamPower(bool includePlayer, IReadOnlyCollection<WorkerProfile> workers, bool applyRandomMultiplier)
    {
        double workerPower = workers.Sum(worker =>
        {
            double starFactor = 1 + (worker.Stars * 0.18);
            double levelFactor = 1 + (worker.Level * 0.12);
            double expertiseFactor = worker.RoleTitle.Contains("CTF", StringComparison.OrdinalIgnoreCase)
                || worker.RoleTitle.Contains("Pentest", StringComparison.OrdinalIgnoreCase)
                || worker.RoleTitle.Contains("Penetrasyon", StringComparison.OrdinalIgnoreCase)
                    ? 1.15
                    : 1.05;
            return worker.SkillPower * starFactor * levelFactor * expertiseFactor;
        });

        int participantCount = workers.Count + (includePlayer ? 1 : 0);
        double synergy = participantCount switch
        {
            1 => 1.0,
            2 => 1.05,
            3 => 1.12,
            4 => 1.20,
            >= 5 => 1.30,
            _ => 1.0
        };
        double playerPower = includePlayer ? 25 : 0;
        double ctfGeniusMultiplier = 1 + (State.Upgrades.CtfGeniusLevel * 0.05);
        double randomMultiplier = applyRandomMultiplier
            ? _random.NextDouble() * 0.14 + 0.93
            : 1.0;

        return (playerPower + workerPower) * synergy * ctfGeniusMultiplier * randomMultiplier;
    }

    public double CalculateCtfTeamPowerPreview(bool includePlayer, IReadOnlyCollection<int> workerIds)
    {
        var workers = State.WorkerPool.Where(worker => workerIds.Contains(worker.Id)).ToList();
        return CalculateCtfTeamPower(includePlayer, workers, applyRandomMultiplier: false);
    }

    public double CalculateCtfTeamPower(bool includePlayer, IReadOnlyCollection<int> workerIds)
    {
        var workers = State.WorkerPool.Where(worker => workerIds.Contains(worker.Id)).ToList();
        return CalculateCtfTeamPower(includePlayer, workers);
    }

    public int CalculateCtfRank(double teamPower, double requiredScore)
    {
        if (requiredScore <= 0)
            return 80;

        double ratio = teamPower / requiredScore;
        if (ratio >= 3.00)
            return 1;
        if (ratio >= 2.00)
            return _random.Next(1, 4);
        if (ratio >= 1.50)
            return _random.Next(1, 11);
        if (ratio >= 1.20)
            return _random.Next(5, 16);
        if (ratio >= 1.00)
            return _random.Next(10, 21);
        if (ratio >= 0.80)
            return _random.Next(15, 31);
        if (ratio >= 0.65)
            return _random.Next(30, 51);
        if (ratio >= 0.50)
            return _random.Next(30, 51);
        if (ratio >= 0.30)
            return _random.Next(50, 65);
        return _random.Next(65, 81);
    }

    public void AdminFinishActiveCtf(bool forceFirstPlace)
    {
        if (!State.IsCtfMatchRunning || State.ActiveCtfTier is not int tier)
        {
            NotificationRaised?.Invoke("Anında bitirilecek aktif CTF maçı yok.", "danger");
            return;
        }

        CompleteCtfMatch(tier, forceFirstPlace);
    }

    public void AdminGrantMoney(double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0)
        {
            NotificationRaised?.Invoke("Eklenecek para 0'dan büyük olmalı.", "danger");
            return;
        }

        AddEarnedMoney(amount);
        NotificationRaised?.Invoke($"Admin: Kasaya {amount:N0} ₺ eklendi.", "success");
        StateUpdated?.Invoke();
    }

    public void AdminGrantLegacyPoints(double amount)
    {
        if (!double.IsFinite(amount) || amount <= 0)
        {
            NotificationRaised?.Invoke("Eklenecek miras puanı 0'dan büyük olmalı.", "danger");
            return;
        }

        State.Upgrades.LegacyPoints += amount;
        NotificationRaised?.Invoke($"Admin: {amount:N0} miras puanı eklendi.", "success");
        StateUpdated?.Invoke();
    }

    public void AdminIncreaseLevel()
    {
        if (State.PlayerLevel >= 50)
        {
            NotificationRaised?.Invoke("En yüksek seviyedesin.", "danger");
            return;
        }

        State.PlayerLevel++;
        NotificationRaised?.Invoke($"Admin: Seviye {State.PlayerLevel} oldu.", "success");
        StateUpdated?.Invoke();
    }

    public void UpgradeSoftware(SoftwareProduct software)
    {
        if (software.Version >= MaximumSoftwareVersion)
        {
            software.Version = MaximumSoftwareVersion;
            NotificationRaised?.Invoke($"{software.Name} en yüksek sürüm olan {MaximumSoftwareVersion}. sürüme ulaştı.", "info");
            StateUpdated?.Invoke();
            return;
        }

        if (State.Money < software.NextUpgradeCost)
        {
            NotificationRaised?.Invoke("Yetersiz bakiye.", "danger");
            return;
        }

        State.Money -= software.NextUpgradeCost;
        software.Version++;
        software.CurrentDailyIncome *= 1.35;
        software.NextUpgradeCost *= 1.8;
        NotificationRaised?.Invoke($"{software.Name} sürüm {software.Version} oldu.", "success");
        StateUpdated?.Invoke();
    }

    public void TakeLoan(bool corporate, double amount)
    {
        var loan = corporate ? State.CorporateLoan : State.StandardLoan;
        if (loan.IsActive)
            return;

        loan.IsActive = true;
        loan.TotalDebtRemaining = amount * (corporate ? 1.3 : 1.2);
        loan.PayoffDiscountExpiresAtUtc = DateTime.UtcNow.AddMinutes(5);
        loan.RemainingDays = 30;
        loan.DailyInstallment = loan.TotalDebtRemaining / loan.RemainingDays;
        State.Money += amount;
        NotificationRaised?.Invoke("Kredi hesabınıza aktarıldı.", "success");
        StateUpdated?.Invoke();
    }

    public void PayLoanPartial(LoanAccount loan, double percentage)
    {
        if (!loan.IsActive || !double.IsFinite(percentage) || percentage <= 0 || percentage > 100 ||
            !double.IsFinite(loan.TotalDebtRemaining) || loan.TotalDebtRemaining <= 0)
        {
            NotificationRaised?.Invoke("Kısmi ödeme yüzdesi geçersiz veya kredi aktif değil.", "danger");
            return;
        }

        double payment = Math.Min(loan.TotalDebtRemaining * percentage / 100, loan.TotalDebtRemaining);
        if (!IsUnlimitedMoneyAdminMode && State.Money < payment)
        {
            NotificationRaised?.Invoke("Kısmi ödeme için bakiye yetersiz.", "danger");
            return;
        }

        ApplyLoanPayment(loan, payment);
        NotificationRaised?.Invoke($"Krediye {payment:N0} ₺ kısmi ödeme yapıldı.", "success");
        StateUpdated?.Invoke();
    }

    public bool IsLoanDiscountAvailable(LoanAccount loan) =>
        loan.IsActive && DateTime.UtcNow < loan.PayoffDiscountExpiresAtUtc;

    public double GetLoanPayoffAmount(LoanAccount loan) =>
        loan.TotalDebtRemaining * (IsLoanDiscountAvailable(loan) ? 0.9 : 1.0);

    public void PayOffLoanFull(LoanAccount loan)
    {
        if (!loan.IsActive || !double.IsFinite(loan.TotalDebtRemaining) || loan.TotalDebtRemaining <= 0)
        {
            NotificationRaised?.Invoke("Kapatılacak aktif kredi bulunamadı.", "danger");
            return;
        }

        bool discountAvailable = IsLoanDiscountAvailable(loan);
        double payment = GetLoanPayoffAmount(loan);
        if (!IsUnlimitedMoneyAdminMode && State.Money < payment)
        {
            NotificationRaised?.Invoke($"Krediyi kapatmak için {payment:N0} ₺ gerekli; bakiyen yetersiz.", "danger");
            return;
        }

        ApplyLoanPayment(loan, payment, loan.TotalDebtRemaining);
        NotificationRaised?.Invoke(
            discountAvailable
                ? $"Kredi %10 erken ödeme indirimiyle {payment:N0} ₺ karşılığında kapatıldı."
                : $"Kredi {payment:N0} ₺ karşılığında tamamen kapatıldı.",
            "success");
        StateUpdated?.Invoke();
    }

    private void ApplyLoanPayment(LoanAccount loan, double payment, double? debtReduction = null)
    {
        loan.TotalDebtRemaining = Math.Max(0, loan.TotalDebtRemaining - (debtReduction ?? payment));
        if (IsUnlimitedMoneyAdminMode)
            State.Money = UnlimitedMoneyBalance;
        else
            State.Money -= payment;

        if (loan.TotalDebtRemaining <= 0.005)
        {
            loan.TotalDebtRemaining = 0;
            loan.IsActive = false;
            loan.DailyInstallment = 0;
            loan.RemainingDays = 0;
            return;
        }

        loan.DailyInstallment = loan.RemainingDays > 0
            ? loan.TotalDebtRemaining / loan.RemainingDays
            : 0;
    }

    public void BuyPermanentUpgrade(string key)
    {
        var property = typeof(PermanentUpgrades).GetProperty(key + "Level");
        if (property is null)
            return;

        int level = (int)(property.GetValue(State.Upgrades) ?? 0);
        if (level >= 10)
            return;

        int cost = PermanentUpgrades.GetUpgradeCost(level);
        if (State.Upgrades.LegacyPoints < cost)
        {
            NotificationRaised?.Invoke("Yetersiz miras puanı.", "danger");
            return;
        }

        State.Upgrades.LegacyPoints -= cost;
        property.SetValue(State.Upgrades, level + 1);
        NotificationRaised?.Invoke("Kalıcı yükseltme alındı.", "success");
        StateUpdated?.Invoke();
    }

    public void SaveGame(string label)
    {
        try
        {
            string savePath = Path.Combine(FileSystem.AppDataDirectory, "wts-save.json");
            string json = JsonSerializer.Serialize(State, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(savePath, json);
            if (label != "Otomatik")
                NotificationRaised?.Invoke($"{label} kaydı oluşturuldu.", "success");
        }
        catch (IOException exception)
        {
            NotificationRaised?.Invoke($"Kayıt dosyası yazılamadı: {exception.Message}", "danger");
        }
        catch (UnauthorizedAccessException exception)
        {
            NotificationRaised?.Invoke($"Kayıt dosyasına erişim reddedildi: {exception.Message}", "danger");
        }
    }

    public void TriggerBankruptcyAndLegacyReset()
    {
        State.Upgrades.LegacyPoints += Math.Max(1, State.PlayerLevel * 20);
        State.Money = 1500;
        State.Reputation = 10;
        State.PlayerLevel = 1;
        State.CurrentXp = 0;
        State.ActiveOperations.Clear();
        State.WorkerPool.Clear();
        NotificationRaised?.Invoke("Prestij sıfırlaması tamamlandı.", "success");
        StateUpdated?.Invoke();
    }
}
