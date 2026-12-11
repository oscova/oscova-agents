using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Globalization;
using Oscova.Agents.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Oscova.Agents.Skills;

/// <summary>
/// Discovers skill names and descriptions from SKILL.md files for settings-time selection.
/// </summary>
public sealed class SkillDiscoverer(ILogger? logger = null)
{
    private const string SkillFileName = "SKILL.md";
    private const int MaxSearchDepth = 2;
    private const int MaxNameLength = 64;
    private const int MaxDescriptionLength = 1024;

    private readonly ILogger _logger = logger ?? NullLogger.Instance;

    /// <summary>Compares assigned and installed skill identities without changing their physical folder names.</summary>
    public static IEqualityComparer<string> NameComparer { get; } = EqualityComparer<string>.Create(
        (a, b) => StringComparer.OrdinalIgnoreCase.Equals(a?.Normalize(NormalizationForm.FormKC), b?.Normalize(NormalizationForm.FormKC)),
        name => StringComparer.OrdinalIgnoreCase.GetHashCode(name.Normalize(NormalizationForm.FormKC)));

    /// <summary>Checks an Agent Skills folder name after Unicode compatibility normalization.</summary>
    public static bool IsValidName(string name)
    {
        var normalized = name.Normalize(NormalizationForm.FormKC);
        var runes = normalized.EnumerateRunes();
        if (runes.Count() is < 1 or > MaxNameLength || normalized.StartsWith('-') ||
            normalized.EndsWith('-') || normalized.Contains("--", StringComparison.Ordinal))
        {
            return false;
        }

        // Unicode alphanumerics include letter numbers and other numbers as well as decimal digits.
        return runes.All(rune => rune.Value == '-' || (!Rune.IsUpper(rune) && Rune.ToLowerInvariant(rune) == rune &&
            (Rune.IsLetterOrDigit(rune) || Rune.GetUnicodeCategory(rune) is UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber)));
    }

    /// <summary>Checks the required description using Unicode characters as the format's unit of length.</summary>
    public static bool IsValidDescription(string description) =>
        !string.IsNullOrWhiteSpace(description) && description.EnumerateRunes().Count() <= MaxDescriptionLength;

    /// <summary>
    /// Discovers available skills from the specified skills root directory.
    /// </summary>
    public IReadOnlyList<DiscoveredSkill> Discover(string skillsDirectoryPath)
    {
        if (string.IsNullOrWhiteSpace(skillsDirectoryPath) || !Directory.Exists(skillsDirectoryPath))
        {
            _logger.LogInformation("Skills directory does not exist: {Path}", skillsDirectoryPath);
            return [];
        }

        var discoveredPaths = new List<string>();
        var root = Path.GetFullPath(skillsDirectoryPath);
        SearchDirectoriesForSkills(root, discoveredPaths, currentDepth: 0);

        // Sort first so duplicate-name resolution stays deterministic across platforms.
        discoveredPaths.Sort(StringComparer.OrdinalIgnoreCase);

        var discoveredSkills = new Dictionary<string, DiscoveredSkill>(NameComparer);
        foreach (string skillDirectoryPath in discoveredPaths)
        {
            DiscoveredSkill? skill = ParseSkillFile(skillDirectoryPath, root);
            if (skill is null)
            {
                continue;
            }

            if (discoveredSkills.ContainsKey(skill.Name))
            {
                _logger.LogWarning(
                    "Duplicate skill name '{SkillName}' discovered at '{SkillDirectoryPath}'. The first alphabetical match wins.",
                    skill.Name,
                    skillDirectoryPath);
                continue;
            }

            discoveredSkills.Add(skill.Name, skill);
        }

        return [.. discoveredSkills.Values.OrderBy(skill => skill.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private static void SearchDirectoriesForSkills(string directoryPath, List<string> results, int currentDepth)
    {
        string skillFilePath = Path.Combine(directoryPath, SkillFileName);
        if (File.Exists(skillFilePath))
        {
            if (!PathHelper.HasSymlinkInPath(skillFilePath, directoryPath))
            {
                results.Add(directoryPath);
            }

            return;
        }

        if (currentDepth >= MaxSearchDepth)
        {
            return;
        }

        IEnumerable<string> subdirectories;
        try
        {
            subdirectories = Directory.EnumerateDirectories(directoryPath).Order(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return;
        }

        foreach (string subdirectoryPath in subdirectories)
        {
            if (!PathHelper.HasSymlinkInPath(subdirectoryPath, directoryPath))
            {
                SearchDirectoriesForSkills(subdirectoryPath, results, currentDepth + 1);
            }
        }
    }

    private DiscoveredSkill? ParseSkillFile(string skillDirectoryPath, string root)
    {
        string skillFilePath = Path.Combine(skillDirectoryPath, SkillFileName);
        if (PathHelper.HasSymlinkInPath(skillFilePath, root)) { return null; }

        string content;
        try
        {
            content = File.ReadAllText(skillFilePath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to read skill file '{SkillFilePath}'.", skillFilePath);
            return null;
        }

        if (!TryParseSkillDocument(content, skillFilePath, out DiscoveredSkill? skill))
        {
            return null;
        }

        return skill;
    }

    private bool TryParseSkillDocument(string content, string skillFilePath, out DiscoveredSkill? skill)
    {
        skill = null;

        if (!SkillFrontmatter.TryRead(content, out IReadOnlyDictionary<string, string> frontmatter))
        {
            _logger.LogError(
                "SKILL.md at '{SkillFilePath}' does not contain valid YAML frontmatter delimited by '---'.",
                skillFilePath);
            return false;
        }

        frontmatter.TryGetValue("name", out string? parsedName);
        frontmatter.TryGetValue("description", out string? parsedDescription);

        if (string.IsNullOrWhiteSpace(parsedName))
        {
            _logger.LogError("SKILL.md at '{SkillFilePath}' is missing a 'name' field in frontmatter.", skillFilePath);
            return false;
        }

        if (!IsValidName(parsedName))
        {
            _logger.LogError(
                "SKILL.md at '{SkillFilePath}' has an invalid 'name' value. It must be {MaxNameLength} characters or fewer and use lowercase letters, numbers, and hyphens only.",
                skillFilePath,
                MaxNameLength);
            return false;
        }

        string directoryName = Path.GetFileName(Path.GetDirectoryName(skillFilePath)) ?? string.Empty;
        if (!string.Equals(parsedName.Normalize(NormalizationForm.FormKC), directoryName.Normalize(NormalizationForm.FormKC), StringComparison.Ordinal))
        {
            _logger.LogError(
                "SKILL.md at '{SkillFilePath}' has skill name '{SkillName}' but the parent directory is '{DirectoryName}'.",
                skillFilePath,
                parsedName,
                directoryName);
            return false;
        }

        if (string.IsNullOrWhiteSpace(parsedDescription))
        {
            _logger.LogError("SKILL.md at '{SkillFilePath}' is missing a 'description' field in frontmatter.", skillFilePath);
            return false;
        }

        if (!IsValidDescription(parsedDescription))
        {
            _logger.LogError(
                "SKILL.md at '{SkillFilePath}' has an invalid 'description' value. It must be {MaxDescriptionLength} characters or fewer.",
                skillFilePath,
                MaxDescriptionLength);
            return false;
        }

        skill = new DiscoveredSkill
        {
            DirectoryPath = Path.GetDirectoryName(skillFilePath)!,
            Name = parsedName,
            Description = parsedDescription
        };

        return true;
    }
}
