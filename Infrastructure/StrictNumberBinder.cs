using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MicroMobility.Web.Infrastructure;

/// <summary>Прив'язка чисел decimal/double. Стандартна інваріантна прив'язка читала «5,5» як 55 (кома — роздільник тисяч).
/// Тут допускається лише одна кома АБО одна крапка як десятковий роздільник; усе інше — помилка валідації українською.</summary>
public class StrictNumberBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var type = context.Metadata.UnderlyingOrModelType;
        return type == typeof(decimal) || type == typeof(double) ? new StrictNumberBinder(type, context.Metadata.IsNullableValueType) : null;
    }
}

public class StrictNumberBinder : IModelBinder
{
    private static readonly Regex Plain = new(@"^[+-]?\d+([.,]\d+)?$", RegexOptions.Compiled);
    private readonly Type _type;
    private readonly bool _nullable;
    public StrictNumberBinder(Type type, bool nullable) { _type = type; _nullable = nullable; }

    public Task BindModelAsync(ModelBindingContext context)
    {
        var result = context.ValueProvider.GetValue(context.ModelName);
        if (result == ValueProviderResult.None) return Task.CompletedTask;
        context.ModelState.SetModelValue(context.ModelName, result);

        var raw = result.FirstValue?.Trim();
        var title = context.ModelMetadata.DisplayName ?? context.ModelMetadata.Name ?? context.ModelName;
        if (string.IsNullOrEmpty(raw))
        {
            if (_nullable) { context.Result = ModelBindingResult.Success(null); return Task.CompletedTask; }
            context.ModelState.TryAddModelError(context.ModelName, "Заповніть це поле.");
            return Task.CompletedTask;
        }
        if (Plain.IsMatch(raw) && decimal.TryParse(raw.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var number))
        {
            context.Result = ModelBindingResult.Success(_type == typeof(decimal) ? number : (object)(double)number);
            return Task.CompletedTask;
        }
        context.ModelState.TryAddModelError(context.ModelName, $"Значення «{raw}» некоректне для поля «{title}».");
        return Task.CompletedTask;
    }
}
