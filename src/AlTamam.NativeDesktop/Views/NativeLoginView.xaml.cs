using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using AlTamam.NativePresentation;

namespace AlTamam.NativeDesktop.Views;

/// <summary>
/// Credentials remain in unbound controls only. The explicitly revealed field
/// has no undo history, and the inactive representation is cleared. No secret
/// is persisted, logged, or bound to a ViewModel property.
/// </summary>
public partial class NativeLoginView : UserControl
{
    public NativeLoginView()
    {
        InitializeComponent();
        RefreshPasswordPolicy();
    }

    private static string ReadCredential(PasswordBox masked, TextBox revealed) =>
        revealed.Visibility == Visibility.Visible ? revealed.Text : masked.Password;

    private void OnPasswordRevealClick(object sender, RoutedEventArgs e) =>
        ToggleCredential(PasswordInput, PasswordRevealInput, PasswordRevealButton, "كلمة المرور");

    private void OnConfirmRevealClick(object sender, RoutedEventArgs e) =>
        ToggleCredential(ConfirmPasswordInput, ConfirmRevealInput, ConfirmRevealButton, "تأكيد كلمة المرور");

    private void ToggleCredential(PasswordBox masked, TextBox revealed, Button toggle, string label)
    {
        if (DataContext is not NativeShellViewModel vm || !vm.IsReady || vm.IsBusy || vm.IsAuthenticated)
            return;
        if (revealed.Visibility == Visibility.Visible)
        {
            masked.Password = revealed.Text;
            revealed.Clear();
            revealed.Visibility = Visibility.Collapsed;
            masked.Visibility = Visibility.Visible;
            SetRevealLabel(toggle, label, false);
            masked.Focus();
        }
        else
        {
            revealed.Text = masked.Password;
            masked.Clear();
            masked.Visibility = Visibility.Collapsed;
            revealed.Visibility = Visibility.Visible;
            SetRevealLabel(toggle, label, true);
            revealed.Focus();
            revealed.CaretIndex = revealed.Text.Length;
        }
        RefreshPasswordPolicy();
    }

    private static void SetRevealLabel(Button toggle, string label, bool visible)
    {
        string action = visible ? "إخفاء" : "إظهار";
        toggle.Content = action;
        toggle.ToolTip = $"{action} {label}";
        AutomationProperties.SetName(toggle, $"{action} {label}");
    }

    private void OnCredentialChanged(object sender, RoutedEventArgs e) => RefreshPasswordPolicy();

    private void RefreshPasswordPolicy()
    {
        // Change events may fire before InitializeComponent finishes.
        if (PasswordInput is null || PasswordRevealInput is null || ConfirmPasswordInput is null ||
            ConfirmRevealInput is null || PasswordPolicyLength is null || PasswordPolicyLetters is null ||
            PasswordPolicyDigits is null || PasswordPolicyCharacters is null || PasswordPolicyMatch is null)
            return;
        string password = ReadCredential(PasswordInput, PasswordRevealInput);
        string confirmation = ReadCredential(ConfirmPasswordInput, ConfirmRevealInput);
        // Display-only checks matching the original first-run UI; the existing
        // canonical server policy still authorizes or rejects actual creation.
        SetPolicy(PasswordPolicyLength, "6 خانات فأكثر", password.Length >= 6);
        SetPolicy(PasswordPolicyLetters, "3 أحرف إنجليزية",
            password.Count(c => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z') >= 3);
        SetPolicy(PasswordPolicyDigits, "3 أرقام", password.Count(c => c is >= '0' and <= '9') >= 3);
        SetPolicy(PasswordPolicyCharacters, "دون مسافات أو محارف تحكم",
            password.Length > 0 && !password.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)));
        SetPolicy(PasswordPolicyMatch, "تطابق كلمتي المرور",
            password.Length > 0 && string.Equals(password, confirmation, StringComparison.Ordinal));
    }

    private static void SetPolicy(TextBlock indicator, string label, bool valid)
    {
        indicator.Text = (valid ? "✓ " : "○ ") + label;
        indicator.SetResourceReference(TextBlock.ForegroundProperty, valid ? "NativeSuccessText" : "NativeMuted");
        AutomationProperties.SetName(indicator, label + (valid ? " — مستوفى" : " — غير مستوفى"));
    }

    private async void OnSubmitClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not NativeShellViewModel vm || !vm.IsReady || vm.IsBusy || vm.IsAuthenticated)
            return;
        string username = UsernameInput.Text;
        string password = PasswordRevealInput.Visibility == Visibility.Visible
            ? PasswordRevealInput.Text : PasswordInput.Password;
        string confirmation = vm.IsFirstRun ? ReadCredential(ConfirmPasswordInput, ConfirmRevealInput) : "";
        string fullName = vm.IsFirstRun ? FullNameInput.Text : "";
        ClearCredentials();
        try
        {
            await vm.LoginAsync(username, password, confirmation, fullName);
        }
        finally
        {
            ClearCredentials();
        }
    }

    private void OnViewVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false) ClearCredentials();
    }

    private void OnViewUnloaded(object sender, RoutedEventArgs e) => ClearCredentials();

    private void ClearCredentials()
    {
        if (PasswordInput is null || PasswordRevealInput is null || PasswordRevealButton is null ||
            ConfirmPasswordInput is null || ConfirmRevealInput is null || ConfirmRevealButton is null)
            return;
        PasswordInput.Clear();
        ConfirmPasswordInput.Clear();
        PasswordRevealInput.Clear();
        ConfirmRevealInput.Clear();
        PasswordRevealInput.Visibility = Visibility.Collapsed;
        ConfirmRevealInput.Visibility = Visibility.Collapsed;
        PasswordInput.Visibility = Visibility.Visible;
        ConfirmPasswordInput.Visibility = Visibility.Visible;
        SetRevealLabel(PasswordRevealButton, "كلمة المرور", false);
        SetRevealLabel(ConfirmRevealButton, "تأكيد كلمة المرور", false);
        RefreshPasswordPolicy();
    }
}
