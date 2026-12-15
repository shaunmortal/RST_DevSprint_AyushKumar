namespace ExamSphere.Api.Models;

public enum UserRole
{
    Admin,
    Examiner,
    Student,
}

public enum Difficulty
{
    Easy,
    Medium,
    Hard,
}

public enum AttemptStatus
{
    InProgress,
    Submitted,
    AutoSubmitted,
}

/// <summary>Browser activity recorded during an attempt. Review signals only, never proof of cheating.</summary>
public enum ActivityType
{
    TabHidden,
    WindowBlur,
    FullscreenExit,
    Copy,
    Cut,
    Paste,
    ContextMenu,
}
