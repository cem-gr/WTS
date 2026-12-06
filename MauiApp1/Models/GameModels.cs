namespace WTS.Models;

public sealed class GameState
{
    public double Money { get; set; } = 1500;
    public int Reputation { get; set; } = 10;
    public int PlayerLevel { get; set; } = 1;
    public double CurrentXp { get; set; }
    public double TotalExperience { get; set; }
    public double Hour { get; set; } = 8;
    public int Year { get; set; } = 1;
    public int Day { get; set; } = 1;
    public bool IsTenXActive { get; set; }
    public double TenXRemainingRealSeconds { get; set; }
    public double TenXCooldownRealSeconds { get; set; }
    public double RedAlertRemainingSeconds { get; set; }
    public bool AutoSaveEnabled { get; set; } = true;
    public bool IsCtfMatchRunning { get; set; }
    public int? ActiveCtfTier { get; set; }
    public double CtfRemainingGameHours { get; set; }
    public double CtfMatchRemainingSeconds { get; set; }
    public double CtfCooldownSeconds { get; set; }
    public bool CtfPlayerParticipates { get; set; } = true;
    public List<int> SelectedCtfWorkerIds { get; } = new();
    public List<int> ActiveCtfWorkerIds { get; } = new();
    public List<CtfMatchResult> CtfMatchHistory { get; } = new();
    public int? LastCtfRank { get; set; }
    public List<WorkerProfile> WorkerPool { get; } = new();
    public List<ActiveOperation> ActiveOperations { get; } = new();
    public List<CtfVenue> CtfVenues { get; } = new();
    public PermanentUpgrades Upgrades { get; set; } = new();
    public LoanAccount StandardLoan { get; set; } = new();
    public LoanAccount CorporateLoan { get; set; } = new();
}

public sealed class PermanentUpgrades
{
    public int CodingReflexLevel { get; set; }
    public int CyberAnalysisLevel { get; set; }
    public int LeadershipLevel { get; set; }
    public int FinanceMasteryLevel { get; set; }
    public int FastLearningLevel { get; set; }
    public int SoftwareArchLevel { get; set; }
    public int CtfGeniusLevel { get; set; }
    public int StartingCapitalLevel { get; set; }
    public double LegacyPoints { get; set; }

    public static int GetUpgradeCost(int level) => 100 * (level + 1);
}

public sealed class WorkerProfile
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string RoleTitle { get; set; } = "";
    public string Flag { get; set; } = "";
    public bool IsFemale { get; set; }
    public int Stars { get; set; } = 1;
    public int Level { get; set; } = 1;
    public double SkillPower { get; set; } = 1;
    public double HireCost { get; set; }
    public double DailySalary { get; set; }
    public bool IsHired { get; set; }
    public bool IsBusy { get; set; }
    public int AvatarRow { get; set; }
    public int AvatarCol { get; set; }
    public string AvatarAsset { get; set; } = "a.png";
}

public sealed class SecurityContract
{
    public string Title { get; set; } = "";
    public string Category { get; set; } = "";
    public string ClientName { get; set; } = "";
    public int Difficulty { get; set; } = 1;
    public double BaseSuccessChance { get; set; } = 0.8;
    public double TotalGameHours { get; set; } = 1;
    public int RequiredWorkers { get; set; } = 1;
    public double RewardMoney { get; set; }
}

public sealed class ActiveOperation
{
    public string Title { get; set; } = "";
    public string ClientName { get; set; } = "";
    public int WorkerId { get; set; }
    public string WorkerName { get; set; } = "";
    public double RemainingGameHours { get; set; }
    public double TotalGameHours { get; set; } = 1;
    public double RewardMoney { get; set; }
}

public sealed class CtfVenue
{
    public int Tier { get; set; }
    public string Name { get; set; } = "";
    public string Country { get; set; } = "";
    public int UnlockLevel { get; set; }
    public int FirstPlaceWins { get; set; }
    public double PrizeMoney { get; set; }
    public double RequiredScoreForFirstPlace { get; set; }
    public double RecommendedTeamScore { get; set; }
    public bool IsConquered { get; set; }
}

public sealed class CtfMatchResult
{
    public int Year { get; set; }
    public int Day { get; set; }
    public string VenueName { get; set; } = "";
    public int Rank { get; set; }
    public string Participants { get; set; } = "";
    public double PrizeMoney { get; set; }
}

public sealed class SoftwareProduct
{
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int Version { get; set; } = 1;
    public double CurrentDailyIncome { get; set; }
    public double NextUpgradeCost { get; set; }
}

public sealed class LoanAccount
{
    public bool IsActive { get; set; }
    public double TotalDebtRemaining { get; set; }
    public double DailyInstallment { get; set; }
    public int RemainingDays { get; set; }
    public DateTime PayoffDiscountExpiresAtUtc { get; set; }
}
