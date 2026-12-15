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

/// <summary>The head position of an identity photo taken in the pre-exam check.</summary>
public enum IdentityPose
{
    Centre,
    Left,
    Right,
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

    /// <summary>The browser's microphone check heard speech-level sound for a few seconds.</summary>
    VoiceDetected,

    /// <summary>
    /// The microphone stopped, was muted, or could not be started, during an exam that requires the camera.
    /// </summary>
    MicrophoneOff,
}
