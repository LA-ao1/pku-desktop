namespace PKUDesktop.Models;

public sealed record StartupOptions(string? SiteId, string? Theme, bool AllowMultiple = false)
{
    public static StartupOptions Parse(IEnumerable<string>? args)
    {
        string? siteId = null;
        string? theme = null;
        var allowMultiple = false;

        if (args is null)
        {
            return new StartupOptions(null, null);
        }

        var list = args as IList<string> ?? args.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            var arg = list[i];
            string? value = null;
            var matched = false;

            if (string.Equals(arg, "--site", StringComparison.OrdinalIgnoreCase))
            {
                matched = true;
                if (i + 1 < list.Count && !list[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    value = list[++i];
                }
            }
            else if (arg.StartsWith("--site=", StringComparison.OrdinalIgnoreCase))
            {
                matched = true;
                value = arg[7..];
            }
            else if (string.Equals(arg, "--theme", StringComparison.OrdinalIgnoreCase))
            {
                matched = true;
                if (i + 1 < list.Count && !list[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    value = list[++i];
                }
            }
            else if (arg.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase))
            {
                matched = true;
                value = arg[8..];
            }
            else if (string.Equals(arg, "--allow-multiple", StringComparison.OrdinalIgnoreCase))
            {
                allowMultiple = true;
                continue;
            }

            if (!matched || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            if (arg.StartsWith("--site", StringComparison.OrdinalIgnoreCase))
            {
                siteId = value.Trim();
            }
            else if (value.Trim().Equals("dark", StringComparison.OrdinalIgnoreCase))
            {
                theme = "dark";
            }
            else if (value.Trim().Equals("light", StringComparison.OrdinalIgnoreCase))
            {
                theme = "light";
            }
        }

        return new StartupOptions(siteId, theme, allowMultiple);
    }
}
