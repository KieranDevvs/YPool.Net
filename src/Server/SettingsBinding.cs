using System;
using System.Collections.Generic;
using System.ComponentModel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace YPool.Server;

/// <summary>
/// Reads settings into the server's options, written out per option instead of reflected on. It reads them as
/// the framework's configuration binder does: keys ignore case; a missing setting (or one given as a section)
/// leaves the default; text is taken as it is; numbers and switches go through the framework's own converters
/// (so <c>" 12 "</c>, <c>0x10</c> and <c>TRUE</c> read, an empty or malformed value is an error); a list is its
/// items in key order, skipping items given as sections.
/// </summary>
internal static class SettingsBinding
{
    private static readonly Int32Converter IntegerConverter = new();
    private static readonly BooleanConverter SwitchConverter = new();

    /// <summary>
    /// Registers <typeparamref name="T"/> as read from <paramref name="section"/> by <paramref name="bind"/>, and
    /// reread when the configuration reloads (as <c>services.Configure&lt;T&gt;(section)</c> does).
    /// </summary>
    public static IServiceCollection ConfigureFrom<T>(this IServiceCollection services, IConfiguration section, Action<T, IConfiguration> bind)
        where T : class
    {
        services.AddOptions<T>().Configure(options => bind(options, section));
        services.AddSingleton<IOptionsChangeTokenSource<T>>(new ConfigurationChangeTokenSource<T>(Options.DefaultName, section));

        return services;
    }

    public static string Text(IConfiguration section, string key, string current) => section.GetSection(key).Value ?? current;

    public static int Integer(IConfiguration section, string key, int current) =>
        Convert(section.GetSection(key), current, value => (int)IntegerConverter.ConvertFromInvariantString(value)!, "System.Int32");

    public static bool Switch(IConfiguration section, string key, bool current) =>
        Convert(section.GetSection(key), current, value => (bool)SwitchConverter.ConvertFromInvariantString(value)!, "System.Boolean");

    public static string[]? TextList(IConfiguration section, string key, string[]? current)
    {
        var items = new List<string>(current ?? []);
        var any = false;

        foreach (var item in section.GetSection(key).GetChildren())
        {
            any = true;

            if (item.Value is { } value)
            {
                items.Add(value);
            }
        }

        return any ? [.. items] : current;
    }

    private static T Convert<T>(IConfigurationSection setting, T current, Func<string, T> convert, string typeName)
    {
        if (setting.Value is not { } value)
        {
            return current;
        }

        try
        {
            return convert(value);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Failed to convert configuration value '{value}' at '{setting.Path}' to type '{typeName}'.", exception);
        }
    }
}
