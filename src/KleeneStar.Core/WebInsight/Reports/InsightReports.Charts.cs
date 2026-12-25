using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KleeneStar.Core.WebInsight.Reports
{
    /// <summary>
    /// The sprint reports (burndown, burnup), the control chart of the cycle time and the
    /// reports of the present state (workload, distribution).
    /// </summary>
    public static partial class InsightReports
    {
        /// <summary>
        /// The key of the burndown of a sprint.
        /// </summary>
        public const string Burndown = "burndown";

        /// <summary>
        /// The key of the burnup of a sprint.
        /// </summary>
        public const string Burnup = "burnup";

        /// <summary>
        /// The key of the control chart of the cycle time.
        /// </summary>
        public const string CycleTime = "cycletime";

        /// <summary>
        /// The key of the open work per assignee.
        /// </summary>
        public const string Workload = "workload";

        /// <summary>
        /// The key of the objects per class and state.
        /// </summary>
        public const string Distribution = "distribution";

        /// <summary>
        /// The most bars the workload and the distribution draw; the rest is summed into one.
        /// </summary>
        private const int MaxGroups = 15;

        /// <summary>
        /// Returns whether a report is cut by sprints, so that neither a period nor the
        /// objects without a workflow are its matter.
        /// </summary>
        /// <param name="report">The report key.</param>
        /// <returns>Whether the report is about sprints.</returns>
        public static bool IsSprintReport(string report)
        {
            return report is Velocity or Burndown or Burnup;
        }

        /// <summary>
        /// Builds the burndown of the running sprint, or of the last completed one: the work
        /// remaining at the end of every day beside the ideal line.
        /// </summary>
        /// <param name="items">The objects with their histories.</param>
        /// <param name="sprints">The sprints of the workspaces.</param>
        /// <param name="now">The present.</param>
        /// <param name="text">Translates a key.</param>
        /// <param name="culture">The culture of the reader.</param>
        /// <returns>The report.</returns>
        public static InsightReportResult BuildBurndown
        (
            IReadOnlyList<InsightReportItem> items,
            IReadOnlyList<InsightReportSprint> sprints,
            DateTime now,
            Func<string, string> text,
            CultureInfo culture
        )
        {
            var run = SprintRun.Of(items, sprints, now);
            var total = run.Planned.Sum(run.Weight);
            var steps = Math.Max(1, run.Days.Count - 1);
            var remaining = run.Days.Select(day => run.Snapshot(day, now) is DateTime at
                ? (double?)(total - run.Planned.Where(x => x.CategoryAt(at) == InsightReportItem.Done).Sum(run.Weight))
                : null).ToList();
            var ideal = run.Days.Select((_, index) => (double?)Round(total - total * index / steps)).ToList();

            return run.Result(Burndown, text, culture,
            [
                new InsightReportSeries { Key = "remaining", Label = text("kleenestar.core:insight.report.series.remaining"), Color = "#FF5733", Data = remaining },
                new InsightReportSeries { Key = "ideal", Label = text("kleenestar.core:insight.report.series.ideal"), Color = "#9AA5B1", Data = ideal }
            ],
            new InsightReportFigure(text("kleenestar.core:insight.report.figure.remaining"), Format(remaining.LastOrDefault(x => x is not null) ?? total, culture)));
        }

        /// <summary>
        /// Builds the burnup of the running sprint, or of the last completed one: the scope
        /// and the work completed at the end of every day. An object created during the sprint
        /// raises the scope on the day it was created.
        /// </summary>
        /// <param name="items">The objects with their histories.</param>
        /// <param name="sprints">The sprints of the workspaces.</param>
        /// <param name="now">The present.</param>
        /// <param name="text">Translates a key.</param>
        /// <param name="culture">The culture of the reader.</param>
        /// <returns>The report.</returns>
        public static InsightReportResult BuildBurnup
        (
            IReadOnlyList<InsightReportItem> items,
            IReadOnlyList<InsightReportSprint> sprints,
            DateTime now,
            Func<string, string> text,
            CultureInfo culture
        )
        {
            var run = SprintRun.Of(items, sprints, now);
            var scope = run.Days.Select(day => run.Snapshot(day, now) is DateTime at
                ? (double?)run.Planned.Where(x => x.Created <= at).Sum(run.Weight)
                : null).ToList();
            var completed = run.Days.Select(day => run.Snapshot(day, now) is DateTime at
                ? (double?)run.Planned.Where(x => x.CategoryAt(at) == InsightReportItem.Done).Sum(run.Weight)
                : null).ToList();

            return run.Result(Burnup, text, culture,
            [
                new InsightReportSeries { Key = "scope", Label = text("kleenestar.core:insight.report.series.scope"), Color = "#6F42C1", Data = scope },
                new InsightReportSeries { Key = "completed", Label = text("kleenestar.core:insight.report.series.completed"), Color = "#28A745", Data = completed }
            ],
            new InsightReportFigure(text("kleenestar.core:insight.report.figure.completed"), Format(completed.LastOrDefault(x => x is not null) ?? 0, culture)));
        }

        /// <summary>
        /// Builds the control chart of the cycle time: from the first time work on an object
        /// began until it was done, average and median per interval. An object done without
        /// ever having been in work has no cycle time.
        /// </summary>
        /// <param name="items">The objects with their histories.</param>
        /// <param name="period">The period.</param>
        /// <param name="now">The present.</param>
        /// <param name="text">Translates a key.</param>
        /// <param name="culture">The culture of the reader.</param>
        /// <returns>The report.</returns>
        public static InsightReportResult BuildCycleTime
        (
            IReadOnlyList<InsightReportItem> items,
            InsightReportPeriod period,
            DateTime now,
            Func<string, string> text,
            CultureInfo culture
        )
        {
            var events = new List<(DateTime At, double Days)>();

            foreach (var item in items.Where(x => x.HasStates))
            {
                var started = item.States
                    .Where(x => x.Category is not "todo" and not InsightReportItem.Done)
                    .Select(x => (DateTime?)x.At)
                    .FirstOrDefault();

                if (started is null)
                {
                    continue;
                }

                events.AddRange(item.Resolutions()
                    .Where(x => x >= started && x >= period.From && x < period.To)
                    .Select(x => (x, (x - started.Value).TotalDays)));
            }

            var averages = new List<double?>();
            var medians = new List<double?>();

            foreach (var bucket in period.Buckets)
            {
                var values = events.Where(x => bucket.Contains(x.At)).Select(x => x.Days).OrderBy(x => x).ToList();

                averages.Add(values.Count == 0 ? null : values.Average());
                medians.Add(values.Count == 0 ? null : Median(values));
            }

            var (factor, axis) = TimeScale(averages);
            var days = events.Select(x => x.Days).OrderBy(x => x).ToList();

            return new InsightReportResult
            {
                Report = CycleTime,
                Title = text(TitleKey(CycleTime)),
                Description = text(DescriptionKey(CycleTime)),
                Chart = "line",
                AxisY = text(axis),
                Labels = [.. period.Buckets.Select(x => period.Label(x, culture))],
                Series =
                [
                    new InsightReportSeries { Key = "average", Label = text("kleenestar.core:insight.report.figure.averagetime"), Color = "#33C1FF", Data = Scale(averages, factor) },
                    new InsightReportSeries { Key = "median", Label = text("kleenestar.core:insight.report.figure.mediantime"), Color = "#6F42C1", Data = Scale(medians, factor) }
                ],
                Empty = days.Count == 0,
                Summary =
                [
                    new(text("kleenestar.core:insight.report.figure.averagetime"), days.Count == 0 ? "-" : FormatDuration(days.Average(), text, culture)),
                    new(text("kleenestar.core:insight.report.figure.mediantime"), days.Count == 0 ? "-" : FormatDuration(Median(days), text, culture)),
                    // nearest rank: 85 of 100 objects took no longer than this
                    new(text("kleenestar.core:insight.report.figure.percentile"), days.Count == 0 ? "-" : FormatDuration(days[(int)Math.Ceiling(0.85 * days.Count) - 1], text, culture)),
                    new(text("kleenestar.core:insight.report.figure.resolved"), Format(days.Count, culture))
                ]
            };
        }

        /// <summary>
        /// Builds the open work per assignee, split by state.
        /// </summary>
        /// <param name="items">The objects with their histories.</param>
        /// <param name="now">The present.</param>
        /// <param name="categories">The status categories.</param>
        /// <param name="name">Names an account.</param>
        /// <param name="text">Translates a key.</param>
        /// <param name="culture">The culture of the reader.</param>
        /// <returns>The report.</returns>
        public static InsightReportResult BuildWorkload
        (
            IReadOnlyList<InsightReportItem> items,
            DateTime now,
            IReadOnlyList<InsightReportCategory> categories,
            Func<Guid, string> name,
            Func<string, string> text,
            CultureInfo culture
        )
        {
            var open = items.Where(x => x.IsOpenAt(now)).ToList();
            var unassigned = text("kleenestar.core:insight.report.group.unassigned");
            var names = open.Where(x => x.AssigneeId is not null)
                .Select(x => x.AssigneeId.Value)
                .Distinct()
                .ToDictionary(x => x, x => name(x) ?? unassigned);

            return Grouped(Workload, open, x => x.AssigneeId is Guid id ? names[id] : unassigned,
                [.. categories.Where(x => x.Key != InsightReportItem.Done)], now, text, culture);
        }

        /// <summary>
        /// Builds the objects per class, split by state.
        /// </summary>
        /// <param name="items">The objects with their histories.</param>
        /// <param name="now">The present.</param>
        /// <param name="categories">The status categories.</param>
        /// <param name="name">Names a class.</param>
        /// <param name="text">Translates a key.</param>
        /// <param name="culture">The culture of the reader.</param>
        /// <returns>The report.</returns>
        public static InsightReportResult BuildDistribution
        (
            IReadOnlyList<InsightReportItem> items,
            DateTime now,
            IReadOnlyList<InsightReportCategory> categories,
            Func<Guid, string> name,
            Func<string, string> text,
            CultureInfo culture
        )
        {
            var tracked = items.Where(x => x.HasStates).ToList();
            var names = tracked.Select(x => x.ClassId).Distinct().ToDictionary(x => x, x => name(x) ?? "-");

            return Grouped(Distribution, tracked, x => names[x.ClassId], categories, now, text, culture);
        }

        /// <summary>
        /// Builds one stacked bar per group, the largest first.
        /// </summary>
        private static InsightReportResult Grouped
        (
            string report,
            IReadOnlyList<InsightReportItem> items,
            Func<InsightReportItem, string> groupOf,
            IReadOnlyList<InsightReportCategory> categories,
            DateTime now,
            Func<string, string> text,
            CultureInfo culture
        )
        {
            var groups = items
                .GroupBy(groupOf, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => (Label: x.Key, Items: x.ToList()))
                .OrderByDescending(x => x.Items.Count)
                .ThenBy(x => x.Label, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            var count = groups.Count;

            if (groups.Count > MaxGroups)
            {
                var rest = groups.Skip(MaxGroups - 1).SelectMany(x => x.Items).ToList();

                groups = [.. groups.Take(MaxGroups - 1), (text("kleenestar.core:insight.report.group.other"), rest)];
            }

            return new InsightReportResult
            {
                Report = report,
                Title = text(TitleKey(report)),
                Description = text(DescriptionKey(report)),
                Chart = "bar",
                Stacked = true,
                AxisY = text("kleenestar.core:insight.report.axis.objects"),
                Labels = [.. groups.Select(x => x.Label)],
                Series =
                [
                    .. categories.Select(category => new InsightReportSeries
                    {
                        Key = category.Key,
                        Label = category.Label,
                        Type = "bar",
                        Color = category.Color,
                        Data = [.. groups.Select(g => (double?)g.Items.Count(x => x.CategoryAt(now) == category.Key))]
                    })
                ],
                Empty = items.Count == 0,
                Summary =
                [
                    new(text("kleenestar.core:insight.report.figure.total"), Format(items.Count, culture)),
                    new(text("kleenestar.core:insight.report.figure.groups"), Format(count, culture))
                ]
            };
        }

        /// <summary>
        /// The sprint a burndown or burnup is about, its days and what is planned into it.
        /// </summary>
        private sealed record SprintRun(InsightReportSprint Sprint, IReadOnlyList<InsightReportItem> Planned, IReadOnlyList<DateTime> Days, bool Points)
        {
            /// <summary>
            /// Picks the running sprint that ends first, or else the sprint completed last.
            /// </summary>
            public static SprintRun Of(IReadOnlyList<InsightReportItem> items, IReadOnlyList<InsightReportSprint> sprints, DateTime now)
            {
                var sprint = sprints.Where(x => x.Active && x.Start is not null).OrderBy(x => x.End ?? DateTime.MaxValue).FirstOrDefault()
                    ?? sprints.Where(x => x.Completed && x.Start is not null).OrderByDescending(x => x.End ?? x.Start).FirstOrDefault();

                if (sprint is null)
                {
                    return new SprintRun(null, [], [], false);
                }

                var planned = items.Where(x => x.SprintId == sprint.Id).ToList();
                var first = DateTime.SpecifyKind(sprint.Start.Value.Date, DateTimeKind.Utc);
                var last = DateTime.SpecifyKind((sprint.End ?? now).Date, DateTimeKind.Utc);
                var count = Math.Clamp((int)(last - first).TotalDays + 1, 1, InsightReportPeriod.MaxBuckets);

                return new SprintRun(sprint, planned, [.. Enumerable.Range(0, count).Select(x => first.AddDays(x))], planned.Any(x => x.StoryPoints is not null));
            }

            /// <summary>
            /// Story points as soon as one object carries an estimate, objects otherwise.
            /// </summary>
            public double Weight(InsightReportItem item) => Points ? item.StoryPoints ?? 0 : 1;

            /// <summary>
            /// The moment a day is measured at, or null for a day still to come.
            /// </summary>
            public DateTime? Snapshot(DateTime day, DateTime now)
            {
                if (day > now)
                {
                    return null;
                }

                var end = day.AddDays(1).AddTicks(-1);

                return end > now ? now : end;
            }

            /// <summary>
            /// Wraps the series into the answer of a sprint report.
            /// </summary>
            public InsightReportResult Result(string report, Func<string, string> text, CultureInfo culture, IReadOnlyList<InsightReportSeries> series, InsightReportFigure figure)
            {
                var unit = text(Points ? "kleenestar.core:insight.report.axis.points" : "kleenestar.core:insight.report.axis.objects");

                return new InsightReportResult
                {
                    Report = report,
                    Title = text(TitleKey(report)),
                    Description = text(DescriptionKey(report)),
                    Chart = "line",
                    AxisY = unit,
                    Labels = [.. Days.Select(x => x.ToString("d", culture ?? CultureInfo.InvariantCulture))],
                    Series = series,
                    Empty = Sprint is null || Planned.Count == 0,
                    Notice = Sprint is null ? text("kleenestar.core:insight.report.velocity.nosprint") : null,
                    Summary = Sprint is null
                        ? []
                        :
                        [
                            new(text("kleenestar.core:insight.report.figure.sprint"), Sprint.Label),
                            figure,
                            new(text("kleenestar.core:insight.report.figure.unit"), unit)
                        ]
                };
            }
        }
    }
}
