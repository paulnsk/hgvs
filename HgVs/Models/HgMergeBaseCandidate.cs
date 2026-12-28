using System;
using System.Collections.Generic;

namespace HgVs.Models;

public class HgMergeBaseCandidate
{
    /// <summary>Шаблон hg log, вывод которого разбирает <see cref="ParseOwnBranch"/>.</summary>
    public const string OwnBranchTemplate =
        "{rev}\\t{branch}\\t{p1rev}\\t{p1.node|short}\\t{p1.branch}\\t{p2rev}\\t{p2.node|short}\\t{p2.branch}\\t{date|isodatesec}\\t{desc|firstline}\\n";

    public string Revision { get; set; }
    public string Branch { get; set; }
    public string Description { get; set; }
    public string Date { get; set; }
    public int RevisionNumber { get; set; }
    public int MergeRevisionNumber { get; set; }
    public bool IsLatestDefault { get; set; }

    /// <summary>Ревизия своей ветки, стоящая перед коммитом MergeRevisionNumber.</summary>
    public bool IsOwnBranch { get; set; }

    /// <summary>После этой ревизии в свою ветку вливали другую.</summary>
    public bool HasMergeAfter { get; set; }

    public string RevisionLabel => "r" + RevisionNumber;
    public string MergeLabel => (IsOwnBranch ? "before r" : "merged at r") + MergeRevisionNumber;

    /// <summary>
    /// Идёт от текущего коммита назад по своей ветке и для каждого коммита возвращает ревизию перед ним:
    /// сравнение с ней показывает, что изменилось начиная с этого коммита. Коммиты ожидаются от новых к старым.
    /// </summary>
    public static List<HgMergeBaseCandidate> ParseOwnBranch(string logOutput, int maxCount)
    {
        var candidates = new List<HgMergeBaseCandidate>();
        int? nextRevision = null;
        var hasMerge = false;
        foreach (var line in logOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split(new[] { '\t' }, 10);
            if (parts.Length != 10 ||
                !int.TryParse(parts[0], out var revision) ||
                !int.TryParse(parts[2], out var firstParent) ||
                !int.TryParse(parts[5], out var secondParent))
                continue;
            if (nextRevision != null && revision != nextRevision) continue;

            var branch = parts[1];
            var isFirstOwn = firstParent >= 0 && parts[4] == branch;
            var isSecondOwn = secondParent >= 0 && parts[7] == branch;
            // Дошли до начала ветки: дальше уже чужая.
            if (!isFirstOwn && !isSecondOwn) break;

            var mergedBranch = secondParent < 0 || isFirstOwn && isSecondOwn ? null : isFirstOwn ? parts[7] : parts[4];
            hasMerge |= mergedBranch != null;
            nextRevision = isFirstOwn ? firstParent : secondParent;
            candidates.Add(new HgMergeBaseCandidate
            {
                Revision = isFirstOwn ? parts[3] : parts[6],
                RevisionNumber = nextRevision.Value,
                Branch = branch,
                Description = mergedBranch != null ? "Before merge with " + mergedBranch : "Before: " + parts[9],
                Date = parts[8].Length >= 19 ? parts[8].Substring(0, 19) : parts[8],
                MergeRevisionNumber = revision,
                IsOwnBranch = true,
                HasMergeAfter = hasMerge
            });
            if (candidates.Count == maxCount) break;
        }
        return candidates;
    }
}
