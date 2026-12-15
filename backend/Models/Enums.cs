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

    /// <summary>The webcam stopped, or could not be started, during an exam that requires it.</summary>
    CameraOff,

    /// <summary>The device had no connection; the duration is how long it lasted.</summary>
    ConnectionLost,

    /// <summary>The exam page was changed outside the app, e.g. the watermark or the paper lock removed.</summary>
    PaperTampered,
}
