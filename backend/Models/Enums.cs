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

    /// <summary>An examiner or admin ended the attempt before its deadline; the answers saved so far were marked.</summary>
    EndedByExaminer,
}

/// <summary>
/// Entries of an attempt's timeline: browser activity (review signals only, never proof of cheating) and the
/// examiner's actions, which only the server records.
/// </summary>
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

    /// <summary>The browser's face check saw no face on the webcam for a few seconds.</summary>
    FaceMissing,

    /// <summary>The browser's face check saw more than one face on the webcam.</summary>
    MultipleFaces,

    /// <summary>The student's head stayed turned away from the screen, or down, for a few seconds.</summary>
    LookingAway,

    /// <summary>The browser's object check saw a mobile phone on the webcam.</summary>
    PhoneDetected,

    /// <summary>Face and phone checks could not run on this device, e.g. the detection models failed to load.</summary>
    FaceCheckOff,

    /// <summary>An examiner or admin sent the student a warning; the text is in WarningShown.</summary>
    ExaminerWarning,

    /// <summary>An examiner or admin ended the student's exam early; the reason is in WarningShown.</summary>
    ExaminerEndedAttempt,

    /// <summary>
    /// The server's AI review flagged a webcam snapshot (a phone, another person, notes...). Recorded only by the
    /// server; the details name the model, its confidence and what it saw.
    /// </summary>
    AiFlag,
}
