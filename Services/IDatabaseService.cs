using System.Data;
using GymMate.Models;

namespace GymMate.Services;

/// <summary>
/// Общий контракт хранилища данных. Приложение использует Microsoft SQL Server,
/// если он доступен, и встроенную SQLite-базу в переносимой сборке.
/// </summary>
public interface IDatabaseService
{
    string ConnectionString { get; }
    string ServerName { get; }
    string DatabaseName { get; }

    void Initialize();

    AuthResult Login(string email, string password);
    AuthResult Register(string name, string email, string password, int age,
        string city, string gym, TrainerApplicationDraft? trainer = null);

    UserAccount? GetUser(int id);
    void UpdateProfile(UserAccount user);
    ProfileStats GetProfileStats(int userId);

    PhoneVerificationStartResult StartPhoneVerification(int userId, string phone);
    PhoneVerificationResult ConfirmPhoneVerification(int userId, string code);

    List<AssignableUser> GetAssignableUsers(int currentUserId);
    bool CreateWorkoutAssignment(int creatorId, int assigneeId, DateTime date,
        TimeSpan time, string gym, bool reminderEnabled);
    List<WorkoutAssignment> GetUpcomingWorkoutAssignments(int userId);

    AdminDashboard GetAdminDashboard();
    List<AdminUserInfo> GetAdminUsers(int limit = 50);
    List<AdminUserInfo> GetManagers();
    ManagerCreationResult CreateManager(string name, int adminId);
    List<AuditLogEntry> GetAuditLog(int limit = 30);
    List<AdminTableInfo> GetAdminTables();
    (DataTable? Table, string Error) LoadAdminTable(string tableName);
    bool SaveAdminTable(string tableName, DataTable table, int adminId, out string error);
    bool AssignManager(int userId, int adminId);
    bool RemoveManager(int userId, int adminId);

    (bool IsDark, bool NotificationsEnabled) GetSettings(int userId);
    void SaveSettings(int userId, bool isDark, bool notificationsEnabled);
    void SetRole(int userId, string role);
    void SetRoleChosen(int userId);

    TrainerApplication? GetTrainerApplication(int userId);
    bool SubmitTrainerApplication(int userId, string specialization,
        int experienceYears, string about, IReadOnlyList<string>? documentPaths = null);
    List<TrainerApplicationDocument> GetDocuments(int applicationId);
    List<TrainerApplication> GetTrainerApplications();
    bool ApproveTrainerApplication(int applicationId, int managerId);
    bool RejectTrainerApplication(int applicationId, int managerId, string? comment = null);

    bool CreateSupportRequest(int userId, string subject, string message);
    List<SupportRequest> GetSupportRequests(int? userId = null);
    bool AnswerSupportRequest(int requestId, int managerId, string reply);

    bool SubmitUserReport(int reporterId, int reportedUserId, string reason, string comment);
    List<UserReportSummary> GetUserReportSummaries();
    bool UpdateUserReportStatus(int reportId, int managerId, string status);

    List<Buddy> GetFeed(int currentUserId, string gym);
    DateTime? GetTodayCheckIn(int userId);
    List<DateTime> GetCheckInTimes(int userId, DateTime? fromUtc = null,
        DateTime? toUtc = null);
    void CheckIn(int userId, string activity = "Тренировка в зале");

    bool SendPartnerRequest(int fromUserId, int toUserId);
    bool AcceptIncomingRequest(int fromUserId, int toUserId);
    void UpdateRequestStatus(int requestId, string status);
    List<PartnerRequestInfo> GetIncomingRequests(int userId);
    List<PartnerRequestInfo> GetOutgoingRequests(int userId);

    void BlockUser(int blockerId, int blockedId);
    void UnblockUser(int blockerId, int blockedId);
    List<BlockedUserInfo> GetBlockedUsers(int userId);

    List<ChatSummary> GetChats(int userId);
    ChatSummary? GetChatPartner(int currentUserId, int otherUserId);
    PartnerProfile? GetPartnerProfile(int currentUserId, int partnerUserId);
    List<ChatMessage> GetMessages(int userId, int otherUserId);
    void MarkMessagesRead(int userId, int otherUserId);
    bool SendMessage(int fromUserId, int toUserId, string text);
    bool DeleteMessage(int userId, int messageId);
}
