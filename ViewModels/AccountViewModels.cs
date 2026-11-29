using System.ComponentModel.DataAnnotations;

namespace MicroMobility.Web.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Вкажіть ім’я"), StringLength(100, ErrorMessage = "{0}: не більше {1} символів")]
    [Display(Name = "Ім’я")] public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть прізвище"), StringLength(100, ErrorMessage = "{0}: не більше {1} символів")]
    [Display(Name = "Прізвище")] public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть електронну пошту"), EmailAddress(ErrorMessage = "Некоректна електронна пошта"), StringLength(255, ErrorMessage = "{0}: не більше {1} символів")]
    [RegularExpression(@"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$", ErrorMessage = "Некоректна електронна пошта (потрібен домен, наприклад name@example.com)")] [Display(Name = "Електронна пошта")] public string Email { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть телефон"), RegularExpression(@"^\+?[0-9]{10,15}$", ErrorMessage = "Телефон: 10–15 цифр, можна з «+»")]
    [Display(Name = "Телефон")] public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть пароль"), StringLength(100, MinimumLength = 8, ErrorMessage = "Пароль — щонайменше 8 символів")]
    [RegularExpression(@"^(?=.*[A-Za-zА-Яа-яІіЇїЄєҐґ])(?=.*\d).+$", ErrorMessage = "Пароль має містити літери та цифри")]
    [DataType(DataType.Password), Display(Name = "Пароль")] public string Password { get; set; } = "";

    [Required(ErrorMessage = "Повторіть пароль"), Compare(nameof(Password), ErrorMessage = "Паролі не збігаються")]
    [DataType(DataType.Password), Display(Name = "Підтвердження пароля")] public string ConfirmPassword { get; set; } = "";
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Вкажіть електронну пошту"), EmailAddress(ErrorMessage = "Некоректна електронна пошта")]
    [Display(Name = "Електронна пошта")] public string Email { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть пароль"), DataType(DataType.Password)]
    [Display(Name = "Пароль")] public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class ProfileViewModel
{
    [Required(ErrorMessage = "Вкажіть ім’я"), StringLength(100, ErrorMessage = "{0}: не більше {1} символів")]
    [Display(Name = "Ім’я")] public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть прізвище"), StringLength(100, ErrorMessage = "{0}: не більше {1} символів")]
    [Display(Name = "Прізвище")] public string LastName { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть телефон"), RegularExpression(@"^\+?[0-9]{10,15}$", ErrorMessage = "Телефон: 10–15 цифр, можна з «+»")]
    [Display(Name = "Телефон")] public string Phone { get; set; } = "";

    public string Email { get; set; } = "";
    public string RoleName { get; set; } = "";
    public DateTime RegistrationDate { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Вкажіть поточний пароль"), DataType(DataType.Password)]
    [Display(Name = "Поточний пароль")] public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть новий пароль"), StringLength(100, MinimumLength = 8, ErrorMessage = "Пароль — щонайменше 8 символів")]
    [RegularExpression(@"^(?=.*[A-Za-zА-Яа-яІіЇїЄєҐґ])(?=.*\d).+$", ErrorMessage = "Пароль має містити літери та цифри")]
    [DataType(DataType.Password), Display(Name = "Новий пароль")] public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Повторіть новий пароль"), Compare(nameof(NewPassword), ErrorMessage = "Паролі не збігаються")]
    [DataType(DataType.Password), Display(Name = "Підтвердження")] public string ConfirmPassword { get; set; } = "";
}

public class ProfilePageViewModel
{
    public ProfileViewModel Profile { get; set; } = new();
    public ChangePasswordViewModel Password { get; set; } = new();
}
