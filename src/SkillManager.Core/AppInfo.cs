using System.Reflection;

namespace SkillManager.Core;

public static class AppInfo
{
    public const string Name = "Claude Skill Manager";
    public const string RepoUrl = "https://github.com/rishigchauhan/claude-skill-manager";

    public static string Version
    {
        get
        {
            var v = typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            var plus = v.IndexOf('+');
            return plus >= 0 ? v[..plus] : v;
        }
    }
}
