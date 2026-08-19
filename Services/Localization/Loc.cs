using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace ChessReader.Services.Localization;

/// <summary>
/// Attaches translation keys to XAML elements, for example
/// <c>loc:Loc.Content="commands.open_image"</c>. Every element that carries one of these
/// properties is remembered with a weak reference and re-translated when the language
/// changes, so switching languages never requires reloading the window.
/// </summary>
public static class Loc
{
    private static readonly List<WeakReference<DependencyObject>> Registered = new();
    private static bool _subscribed;

    /// <summary>Key applied to a text property (TextBlock, Run, MenuFlyoutItem).</summary>
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.RegisterAttached("Text", typeof(string), typeof(Loc),
            new PropertyMetadata(null, OnKeyChanged));

    /// <summary>Key applied to the Content of a ContentControl such as a Button.</summary>
    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.RegisterAttached("Content", typeof(string), typeof(Loc),
            new PropertyMetadata(null, OnKeyChanged));

    /// <summary>Key applied to the Header of an input control.</summary>
    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.RegisterAttached("Header", typeof(string), typeof(Loc),
            new PropertyMetadata(null, OnKeyChanged));

    /// <summary>Key applied to the PlaceholderText of a text input.</summary>
    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.RegisterAttached("Placeholder", typeof(string), typeof(Loc),
            new PropertyMetadata(null, OnKeyChanged));

    /// <summary>Key applied to the tooltip of any element.</summary>
    public static readonly DependencyProperty TipProperty =
        DependencyProperty.RegisterAttached("Tip", typeof(string), typeof(Loc),
            new PropertyMetadata(null, OnKeyChanged));

    /// <summary>Key applied to the automation name, so screen readers follow the language too.</summary>
    public static readonly DependencyProperty AutomationNameProperty =
        DependencyProperty.RegisterAttached("AutomationName", typeof(string), typeof(Loc),
            new PropertyMetadata(null, OnKeyChanged));

    public static string? GetText(DependencyObject element) => (string?)element.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string? value) => element.SetValue(TextProperty, value);

    public static string? GetContent(DependencyObject element) => (string?)element.GetValue(ContentProperty);

    public static void SetContent(DependencyObject element, string? value) => element.SetValue(ContentProperty, value);

    public static string? GetHeader(DependencyObject element) => (string?)element.GetValue(HeaderProperty);

    public static void SetHeader(DependencyObject element, string? value) => element.SetValue(HeaderProperty, value);

    public static string? GetPlaceholder(DependencyObject element) => (string?)element.GetValue(PlaceholderProperty);

    public static void SetPlaceholder(DependencyObject element, string? value) =>
        element.SetValue(PlaceholderProperty, value);

    public static string? GetTip(DependencyObject element) => (string?)element.GetValue(TipProperty);

    public static void SetTip(DependencyObject element, string? value) => element.SetValue(TipProperty, value);

    public static string? GetAutomationName(DependencyObject element) =>
        (string?)element.GetValue(AutomationNameProperty);

    public static void SetAutomationName(DependencyObject element, string? value) =>
        element.SetValue(AutomationNameProperty, value);

    private static void OnKeyChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        EnsureSubscribed();
        Register(element);
        Apply(element);
    }

    private static void EnsureSubscribed()
    {
        if (_subscribed)
        {
            return;
        }

        _subscribed = true;
        LocalizationService.Instance.LanguageChanged += (_, _) => ApplyToAll();
    }

    private static void Register(DependencyObject element)
    {
        for (int i = Registered.Count - 1; i >= 0; i--)
        {
            if (!Registered[i].TryGetTarget(out DependencyObject? existing))
            {
                Registered.RemoveAt(i);
                continue;
            }

            if (ReferenceEquals(existing, element))
            {
                return;
            }
        }

        Registered.Add(new WeakReference<DependencyObject>(element));
    }

    private static void ApplyToAll()
    {
        for (int i = Registered.Count - 1; i >= 0; i--)
        {
            if (!Registered[i].TryGetTarget(out DependencyObject? element))
            {
                Registered.RemoveAt(i);
                continue;
            }

            Apply(element);
        }
    }

    private static void Apply(DependencyObject element)
    {
        LocalizationService localization = LocalizationService.Instance;

        ApplyText(element, GetText(element), localization);
        ApplyContent(element, GetContent(element), localization);
        ApplyHeader(element, GetHeader(element), localization);
        ApplyPlaceholder(element, GetPlaceholder(element), localization);

        string? tipKey = GetTip(element);
        if (tipKey is not null)
        {
            ToolTipService.SetToolTip(element, localization.Get(tipKey));
        }

        string? automationKey = GetAutomationName(element);
        if (automationKey is not null)
        {
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(element, localization.Get(automationKey));
        }
    }

    private static void ApplyText(DependencyObject element, string? key, LocalizationService localization)
    {
        if (key is null)
        {
            return;
        }

        string value = localization.Get(key);

        switch (element)
        {
            case TextBlock textBlock:
                textBlock.Text = value;
                break;

            case Run run:
                run.Text = value;
                break;

            case MenuFlyoutItem menuItem:
                menuItem.Text = value;
                break;

            default:
                TrySetByReflection(element, "Text", value);
                break;
        }
    }

    private static void ApplyContent(DependencyObject element, string? key, LocalizationService localization)
    {
        if (key is null)
        {
            return;
        }

        string value = localization.Get(key);

        if (element is ContentControl contentControl)
        {
            contentControl.Content = value;
            return;
        }

        TrySetByReflection(element, "Content", value);
    }

    private static void ApplyHeader(DependencyObject element, string? key, LocalizationService localization)
    {
        if (key is null)
        {
            return;
        }

        string value = localization.Get(key);

        switch (element)
        {
            case TextBox textBox:
                textBox.Header = value;
                break;

            case ComboBox comboBox:
                comboBox.Header = value;
                break;

            case ToggleSwitch toggleSwitch:
                toggleSwitch.Header = value;
                break;

            case Expander expander:
                expander.Header = value;
                break;

            default:
                TrySetByReflection(element, "Header", value);
                break;
        }
    }

    private static void ApplyPlaceholder(DependencyObject element, string? key, LocalizationService localization)
    {
        if (key is null)
        {
            return;
        }

        string value = localization.Get(key);

        switch (element)
        {
            case TextBox textBox:
                textBox.PlaceholderText = value;
                break;

            case ComboBox comboBox:
                comboBox.PlaceholderText = value;
                break;

            default:
                TrySetByReflection(element, "PlaceholderText", value);
                break;
        }
    }

    private static void TrySetByReflection(DependencyObject element, string propertyName, string value)
    {
        PropertyInfo? property = element.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
        if (property is null || !property.CanWrite)
        {
            return;
        }

        if (property.PropertyType == typeof(string) || property.PropertyType == typeof(object))
        {
            property.SetValue(element, value);
        }
    }
}
