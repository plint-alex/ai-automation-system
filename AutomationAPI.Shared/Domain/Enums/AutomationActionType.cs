namespace AutomationAPI.Shared.Domain.Enums;

/// <summary>
/// Types of automation actions that can be performed
/// </summary>
public enum AutomationActionType
{
    Navigate,
    Click,
    FillField,
    SubmitForm,
    ExecuteScript,
    TakeScreenshot,
    WaitForElement,
    UploadFile
}
