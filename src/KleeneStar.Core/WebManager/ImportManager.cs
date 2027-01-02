using WebExpress.WebCore.WebMessage;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebApp.WebMessageQueue;

namespace KleeneStar.Core.WebManager
{
    using Object = KleeneStar.Model.Entities.Object;

    /// <summary>
    /// Keeps the imports of the workspaces and runs them.
    /// </summary>
    /// <remarks>
    /// A run happens on behalf of the account that last saved the import and only while that
    /// account still administers the workspace. It writes through the object manager, so
    /// history, automation and notices behave as for a person's edits; the notifications of the
    /// single objects are silenced. An object is found again through the key column
    /// (<see cref="ImportLink"/>), never by its content, so an import changes only what it
    /// created itself. Rows that disappear from the source leave their objects as they are.
    /// </remarks>
    public sealed class ImportManager : IImportManager
    {
        /// <summary>The mapping target of the summary.</summary>
        public const string SummaryTarget = "summary";

        /// <summary>The mapping target of the description.</summary>
        public const string DescriptionTarget = "description";

        /// <summary>The mapping target of the assignee.</summary>
        public const string AssigneeTarget = "assignee";

        /// <summary>The prefix of the mapping targets naming a field by id.</summary>
        public const string FieldTarget = "field:";

        private const int LogLimit = 200;
        private static readonly TimeSpan _lease = TimeSpan.FromMinutes(15);

        private readonly ConcurrentQueue<(Guid Id, bool Scheduled, IRequest Requester)> _queue = new();
        private readonly ConcurrentDictionary<Guid, bool> _queued = new();
        private readonly SemaphoreSlim _signal = new(0);
        private readonly CancellationTokenSource _stop = new();
        private readonly object _workerGate = new();
        private Task _worker;

        /// <summary>Raised after an import was added.</summary>
        public event EventHandler<ImportDefinition> ImportAdded;

        /// <summary>Raised after an import was changed.</summary>
        public event EventHandler<ImportDefinition> ImportUpdated;

        /// <summary>Raised after an import was removed.</summary>
        public event EventHandler<ImportDefinition> ImportRemoved;

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private ImportManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
        }

        /// <inheritdoc cref="IImportManager.GetImports"/>
        public IReadOnlyList<ImportDefinition> GetImports(Guid workspaceId)
        {
            return ModelHub.GetImportDefinitions(workspaceId);
        }

        /// <summary>
        /// Returns an import.
        /// </summary>
        /// <param name="id">The import.</param>
        /// <returns>The import, or null.</returns>
        public ImportDefinition GetImport(Guid id)
        {
            return ModelHub.GetImportDefinition(id);
        }

        /// <summary>
        /// Checks an import.
        /// </summary>
        /// <param name="definition">The import.</param>
        /// <returns>The problems.</returns>
        public IReadOnlyList<ImportMessage> Validate(ImportDefinition definition)
        {
            var problems = new List<ImportMessage>();
            var workspace = CoreHub.WorkspaceManager.GetWorkspace(definition.WorkspaceId);
            var source = CoreHub.ImportSourceManager.Get(definition.SourceType);
            var @class = CoreHub.ClassManager.GetClass(definition.ClassId);

            if (string.IsNullOrWhiteSpace(definition.Name) || definition.Name.Length > 128)
            {
                problems.Add(ImportMessage.Problem("name"));
            }

            // an import writes into its own workspace only
            if (workspace is null || @class is null || @class.WorkspaceId != definition.WorkspaceId)
            {
                problems.Add(ImportMessage.Problem("class"));
            }

            if (source is null)
            {
                problems.Add(ImportMessage.Problem("source", definition.SourceType ?? string.Empty));
            }

            if (definition.Schedule == ImportScheduleKind.Interval && definition.IntervalMinutes < ImportSchedule.MinimumInterval)
            {
                problems.Add(ImportMessage.Problem("interval", ImportSchedule.MinimumInterval.ToString()));
            }

            if (definition.Schedule is ImportScheduleKind.Daily or ImportScheduleKind.Weekly && !ImportSchedule.TryParseTime(definition.TimeOfDay, out _))
            {
                problems.Add(ImportMessage.Problem("time"));
            }

            var mapping = ImportMapping.Parse(definition.Mapping);

            if (string.IsNullOrWhiteSpace(definition.KeyColumn) || !mapping.Targets.Contains(SummaryTarget))
            {
                problems.Add(ImportMessage.Problem("mapping"));
            }

            problems.AddRange(mapping.Problems);

            return problems;
        }

        /// <summary>
        /// Adds an import.
        /// </summary>
        /// <param name="definition">The import.</param>
        public void AddImport(ImportDefinition definition)
        {
            definition.Created = definition.Updated = DateTime.UtcNow;
            definition.NextRun = NextRun(definition);

            ModelHub.Add(definition);
            ImportAdded?.Invoke(this, definition);
            Changed();
        }

        /// <summary>
        /// Updates an import.
        /// </summary>
        /// <param name="definition">The import.</param>
        public void UpdateImport(ImportDefinition definition)
        {
            definition.Updated = DateTime.UtcNow;
            definition.NextRun = NextRun(definition);

            ModelHub.Update(definition);
            ImportUpdated?.Invoke(this, definition);
            Changed();
        }

        /// <summary>
        /// Removes an import.
        /// </summary>
        /// <param name="id">The import.</param>
        public void RemoveImport(Guid id)
        {
            var definition = GetImport(id);

            if (definition is not null)
            {
                ModelHub.Remove(definition);
                ImportRemoved?.Invoke(this, definition);
                Changed();
            }
        }

        /// <summary>
        /// Reads the source of an import.
        /// </summary>
        /// <param name="definition">The import.</param>
        /// <returns>The columns and rows.</returns>
        public ImportData Read(ImportDefinition definition)
        {
            var source = CoreHub.ImportSourceManager.Get(definition.SourceType)
                ?? throw new ImportException("source", definition.SourceType ?? string.Empty);
            var workspace = CoreHub.WorkspaceManager.GetWorkspace(definition.WorkspaceId)
                ?? throw new ImportException("class");

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));

            try
            {
                return source.Read(new ImportSourceContext
                {
                    Values = ReadMap(definition.Settings),
                    Workspace = workspace,
                    Options = CoreHub.ImportOptions,
                    Directory = DirectoryOf(workspace),
                    Cancellation = timeout.Token
                });
            }
            catch (ImportException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // a source of a plugin may throw anything
                CoreHub.HttpServerContext?.Log?.Exception(ex);

                throw new ImportException("read", ex.Message);
            }
        }

        /// <summary>
        /// Returns the directory the files of a workspace are read from, creating it.
        /// </summary>
        /// <param name="workspace">The workspace.</param>
        /// <returns>The directory.</returns>
        public static string DirectoryOf(Workspace workspace)
        {
            var root = Path.Combine
            (
                AppContext.BaseDirectory,
                CoreHub.HttpServerContext?.DataPath ?? "data",
                CoreHub.ImportOptions.Directory ?? "import"
            );
            var name = string.Concat((workspace.Key ?? workspace.Id.ToString()).Split(Path.GetInvalidFileNameChars())).Trim('.');
            var directory = Path.GetFullPath(Path.Combine(root, name.Length > 0 ? name : workspace.Id.ToString()));

            Directory.CreateDirectory(directory);

            return directory;
        }

        /// <summary>
        /// Reads a JSON object of strings as a map.
        /// </summary>
        /// <param name="json">The text. May be null.</param>
        /// <returns>The map; empty for nothing readable.</returns>
        public static Dictionary<string, string> ReadMap(string json)
        {
            try
            {
                return string.IsNullOrWhiteSpace(json)
                    ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(JsonSerializer.Deserialize<Dictionary<string, string>>(json), StringComparer.OrdinalIgnoreCase);
            }
            catch (JsonException)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
        }

        /// <summary>
        /// Reads the messages of a run.
        /// </summary>
        /// <param name="log">The stored log.</param>
        /// <returns>The messages.</returns>
        public static IReadOnlyList<ImportMessage> ReadLog(string log)
        {
            try
            {
                return string.IsNullOrWhiteSpace(log) ? [] : JsonSerializer.Deserialize<List<ImportMessage>>(log);
            }
            catch (JsonException)
            {
                return [];
            }
        }

        /// <summary>
        /// Returns the latest runs of an import.
        /// </summary>
        /// <param name="id">The import.</param>
        /// <param name="count">How many.</param>
        /// <returns>The runs.</returns>
        public IReadOnlyList<ImportRun> GetRuns(Guid id, int count = 10)
        {
            return ModelHub.GetImportRuns(id, count);
        }

        /// <summary>
        /// Queues the imports that are due.
        /// </summary>
        /// <param name="now">The current time (UTC).</param>
        public void RunDue(DateTime now)
        {
            foreach (var id in ModelHub.GetDueImportIds(now))
            {
                Queue(id, true);
            }
        }

        /// <summary>
        /// Queues a run.
        /// </summary>
        /// <param name="id">The import.</param>
        /// <param name="scheduled">Whether the schedule asks for it.</param>
        /// <param name="requester">The request of the person who asked, who is told the outcome.</param>
        /// <returns>False when the import is waiting already.</returns>
        public bool Queue(Guid id, bool scheduled = false, IRequest requester = null)
        {
            // an import waiting already is not queued twice
            if (!_queued.TryAdd(id, true))
            {
                return false;
            }

            _queue.Enqueue((id, scheduled, requester));

            lock (_workerGate)
            {
                _worker ??= Task.Factory.StartNew(Work, _stop.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }

            _signal.Release();

            return true;
        }

        /// <summary>
        /// Runs an import.
        /// </summary>
        /// <param name="id">The import.</param>
        /// <param name="scheduled">Whether the schedule started it.</param>
        /// <returns>The run, or null when the import is gone or already running.</returns>
        public ImportRun Run(Guid id, bool scheduled = false)
        {
            var now = DateTime.UtcNow;

            if (!ModelHub.TryLockImport(id, now, now + _lease))
            {
                return null;
            }

            try
            {
                var definition = GetImport(id);

                if (definition is null)
                {
                    return null;
                }

                // the next run is set before this one starts, so a crash does not repeat it at once
                ModelHub.SetImportNextRun(id, NextRun(definition));

                var run = new ImportRun { DefinitionId = id, Started = now, Status = ImportRunStatus.Running, Scheduled = scheduled };
                var log = new List<ImportMessage>();

                ModelHub.Save(run);
                // the run is in the table while it is running
                _ = DataChangedNotifier.NotifyAsync<ImportRun>(DataChangeOperation.Created);

                try
                {
                    Execute(definition, run, log);
                    run.Status = run.Failed > 0 ? ImportRunStatus.PartiallyFailed : ImportRunStatus.Succeeded;
                }
                catch (ImportException ex)
                {
                    log.Add(ex.Problem);
                    run.Status = ImportRunStatus.Failed;
                }
                catch (Exception ex)
                {
                    CoreHub.HttpServerContext?.Log?.Exception(ex);
                    log.Add(ImportMessage.Problem("read", ex.Message));
                    run.Status = ImportRunStatus.Failed;
                }

                run.Finished = DateTime.UtcNow;
                run.Log = JsonSerializer.Serialize(log.Take(LogLimit));
                ModelHub.Save(run);
                _ = DataChangedNotifier.NotifyAsync<ImportRun>(DataChangeOperation.Updated);
                Changed();

                return run;
            }
            finally
            {
                ModelHub.SetImportLock(id, null);
            }
        }

        /// <summary>
        /// Stops the worker.
        /// </summary>
        public void Dispose()
        {
            _stop.Cancel();
        }

        /// <summary>
        /// Has the open overviews of the imports read again.
        /// </summary>
        private static void Changed()
        {
            _ = DataChangedNotifier.NotifyAsync<ImportDefinition>(DataChangeOperation.Updated);
        }

        private static DateTime? NextRun(ImportDefinition definition)
        {
            return ImportSchedule.Next(definition, DateTime.UtcNow);
        }

        private void Work()
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    _signal.Wait(_stop.Token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                while (_queue.TryDequeue(out var job))
                {
                    _queued.TryRemove(job.Id, out _);

                    try
                    {
                        var run = Run(job.Id, job.Scheduled);

                        if (job.Requester is not null && GetImport(job.Id) is { } definition)
                        {
                            ImportNotices.Finished(definition, run, job.Requester);
                        }
                    }
                    catch (Exception ex)
                    {
                        CoreHub.HttpServerContext?.Log?.Exception(ex);
                    }
                }
            }
        }

        /// <summary>
        /// Reads the source and writes the rows.
        /// </summary>
        private void Execute(ImportDefinition definition, ImportRun run, List<ImportMessage> log)
        {
            var problems = Validate(definition);

            if (problems.Count > 0)
            {
                log.AddRange(problems.Skip(1));

                throw new ImportException(problems[0].Key[ImportMessage.Prefix.Length..], problems[0].Arguments);
            }

            var workspace = CoreHub.WorkspaceManager.GetWorkspace(definition.WorkspaceId);
            var owner = definition.CreatorId ?? Guid.Empty;

            // whoever saved the import must still be allowed to: a withdrawn right stops it
            if (owner == Guid.Empty
                || CoreHub.IdentityManager.GetIdentity(owner) is not { State: IdentityState.Active }
                || !CoreHub.PermissionManager.IsGranted(owner, typeof(WorkspaceManageProfilesPermission), PageAuthorization.ChainOf(workspace)))
            {
                throw new ImportException("owner");
            }

            if (workspace.State == WorkspaceState.Archived)
            {
                throw new ImportException("archived");
            }

            var mapping = ImportMapping.Parse(definition.Mapping);
            var fields = ClassFields.Active(definition.ClassId);
            var mapped = fields
                .Where(x => mapping.Targets.Contains(FieldTarget + x.Id) && ImportValueConverter.Supports(x))
                .ToList();

            var data = Read(definition);
            var missing = mapping.Columns.Append(definition.KeyColumn)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .FirstOrDefault(x => !data.Columns.Contains(x, StringComparer.OrdinalIgnoreCase));

            // a column that vanished would otherwise empty the attribute on every object
            if (missing is not null)
            {
                throw new ImportException("column", missing);
            }

            var limit = Math.Max(1, CoreHub.ImportOptions.MaxRows);

            if (data.Rows.Count > limit)
            {
                log.Add(ImportMessage.Problem("rows", limit.ToString()));
            }

            var links = ModelHub.GetImportLinks(definition.Id);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var renewed = DateTime.UtcNow;

            using var identity = CoreHub.SessionManager.BeginIdentity(owner);
            using var silent = CoreHub.BeginSilentNotifications();
            using var batch = ObjectChangeNotices.Batch();

            foreach (var row in data.Rows.Take(limit))
            {
                _stop.Token.ThrowIfCancellationRequested();
                run.Read++;

                if (DateTime.UtcNow - renewed > TimeSpan.FromMinutes(1))
                {
                    renewed = DateTime.UtcNow;
                    ModelHub.SetImportLock(definition.Id, renewed + _lease);
                }

                var key = row.GetValueOrDefault(definition.KeyColumn)?.Trim();

                if (string.IsNullOrEmpty(key) || key.Length > 512 || !seen.Add(key))
                {
                    run.Skipped++;
                    log.Add(ImportMessage.Problem("key", run.Read.ToString(), key ?? string.Empty));

                    continue;
                }

                try
                {
                    Take(definition, run, row, data.Columns, key, links, mapping, mapped, fields, log, owner);
                }
                catch (ImportException ex)
                {
                    run.Failed++;
                    log.Add(ImportMessage.Problem("row", run.Read.ToString(), key));
                    log.Add(ex.Problem);
                }
                catch (InvalidOperationException ex)
                {
                    // a refusal of the object manager: hierarchy rule, abstract workspace
                    run.Failed++;
                    log.Add(ImportMessage.Problem("row", run.Read.ToString(), key));
                    log.Add(ImportMessage.Problem("read", ex.Message));
                }
            }
        }

        /// <summary>
        /// Writes one row.
        /// </summary>
        private static void Take
        (
            ImportDefinition definition,
            ImportRun run,
            IReadOnlyDictionary<string, string> row,
            IEnumerable<string> columns,
            string key,
            Dictionary<string, Guid> links,
            ImportMapping mapping,
            List<Field> mapped,
            List<Field> fields,
            List<ImportMessage> log,
            Guid owner
        )
        {
            Object existing = null;

            if (links.TryGetValue(key, out var objectId))
            {
                // read without the security levels: an object the owner cannot see must not be
                // taken for gone and created a second time
                using var unrestricted = CoreHub.SecurityLevelManager.BeginUnrestricted();

                existing = CoreHub.ObjectManager.GetObject(objectId);
            }

            if ((existing is null && definition.Behavior == ImportBehavior.UpdateOnly)
                || (existing is not null && definition.Behavior == ImportBehavior.CreateOnly))
            {
                run.Skipped++;

                return;
            }

            // an object moved to another workspace is no longer this import's to write
            if (existing is not null && (existing.WorkspaceId != definition.WorkspaceId || existing.ClassId != definition.ClassId))
            {
                run.Skipped++;

                return;
            }

            if (existing is not null && !CoreHub.SecurityLevelManager.IsCleared(owner, existing.SecurityLevelId ?? Guid.Empty) && existing.SecurityLevelId is not null)
            {
                run.Skipped++;

                return;
            }

            var result = mapping.Apply(row, columns, definition.WorkspaceId);

            if (result.Skipped)
            {
                run.Skipped++;

                if (!string.IsNullOrEmpty(result.Message))
                {
                    log.Add(ImportMessage.Problem("skipped", run.Read.ToString(), result.Message));
                }

                return;
            }

            // an attribute the mapping does not fill for this row stays as it is
            string Cell(string target) => result.Values.TryGetValue(target, out var value) ? value.Trim() : null;

            var summary = Cell(SummaryTarget) ?? existing?.Summary;
            var description = Cell(DescriptionTarget);
            var assigneeText = Cell(AssigneeTarget);
            Guid? assignee = null;

            if (string.IsNullOrEmpty(summary))
            {
                throw new ImportException("required", SummaryTarget);
            }

            if (!string.IsNullOrEmpty(assigneeText))
            {
                assignee = IdentityResolver.Resolve(assigneeText)?.Id ?? throw new ImportException("value", AssigneeTarget, assigneeText);
            }

            // every cell is converted before anything is written: a refused row leaves no trace
            var values = mapped
                .Where(x => result.Values.ContainsKey(FieldTarget + x.Id))
                .ToDictionary(x => x.Id, x => ImportValueConverter.Convert(x, Cell(FieldTarget + x.Id)));

            using var held = ObjectWriteRules.HoldUnique(fields.Where(x => values.ContainsKey(x.Id)));

            foreach (var field in fields.Where(x => x.FieldType != FieldType.Workflow))
            {
                var given = values.TryGetValue(field.Id, out var value);

                if (field.Required && (given ? value.Length == 0 : existing is null))
                {
                    throw new ImportException("required", field.Name);
                }

                if (given && ObjectWriteRules.IsTaken(field, value, existing?.Id ?? Guid.Empty))
                {
                    throw new ImportException("unique", field.Name, value);
                }
            }

            if (ReferenceFilter.Refused(definition.ClassId, existing?.Id ?? Guid.Empty, values).FirstOrDefault() is { } refused)
            {
                throw new ImportException("reference", refused.Name);
            }

            var text = string.IsNullOrEmpty(description) ? string.Empty : ProseText.ForStorage(description);

            if (existing is null)
            {
                Create(definition, key, summary, text, assignee, values, owner);
                run.CreatedCount++;

                return;
            }

            var current = CoreHub.ValueManager.GetData([existing.Id], values.Keys);
            var changedValues = values
                .Where(x => !string.Equals(current.GetValueOrDefault((existing.Id, x.Key)) ?? string.Empty, x.Value, StringComparison.Ordinal))
                .ToList();
            var changed = existing.Summary != summary
                || (description is not null && (existing.Description ?? string.Empty) != text)
                || (assigneeText is not null && existing.AssigneeId != assignee);

            if (!changed && changedValues.Count == 0)
            {
                run.Unchanged++;

                return;
            }

            using var scope = CoreHub.CommitManager.BeginCommit(existing.Id, CommitType.Updated, owner);
            using var lifted = CoreHub.SecurityLevelManager.BeginUnrestricted();

            foreach (var (fieldId, value) in changedValues)
            {
                Write(existing.Id, fieldId, value);
            }

            existing.Summary = summary;
            existing.Description = description is null ? existing.Description : text;
            existing.AssigneeId = assigneeText is null ? existing.AssigneeId : assignee;
            existing.UpdaterId = owner;
            existing.Updated = DateTime.UtcNow;

            // the navigation properties of a read would override the ids just set
            existing.Assignee = null;
            existing.Updater = null;

            CoreHub.ObjectManager.Update(existing);
            run.UpdatedCount++;
        }

        private static void Create
        (
            ImportDefinition definition,
            string key,
            string summary,
            string description,
            Guid? assignee,
            Dictionary<Guid, string> values,
            Guid owner
        )
        {
            var level = CoreHub.SecurityLevelManager.GetDefaultSecurityLevel(definition.ClassId);
            var now = DateTime.UtcNow;
            var @object = new Object
            {
                Key = CoreHub.ObjectManager.NextObjectKey(definition.WorkspaceId),
                WorkspaceId = definition.WorkspaceId,
                ClassId = definition.ClassId,
                Summary = summary,
                Description = description,
                AssigneeId = assignee,
                CreatorId = owner,
                SecurityLevelId = level is not null && CoreHub.SecurityLevelManager.IsCleared(owner, level.Id) ? level.Id : null,
                Created = now,
                Updated = now
            };

            using var scope = CoreHub.CommitManager.BeginCommit(@object.Id, CommitType.Created, owner);

            CoreHub.ObjectManager.Add(@object);

            foreach (var (fieldId, value) in values.Where(x => x.Value.Length > 0))
            {
                Write(@object.Id, fieldId, value);
            }

            WorkflowStart.Apply(@object);

            ModelHub.Add(new ImportLink { DefinitionId = definition.Id, ExternalKey = key, ObjectId = @object.Id });
        }

        private static void Write(Guid objectId, Guid fieldId, string data)
        {
            var existing = CoreHub.ValueManager.GetValue(objectId, fieldId);

            if (existing is null)
            {
                if (data.Length > 0)
                {
                    CoreHub.ValueManager.Add(new Value { ObjectId = objectId, FieldId = fieldId, Data = data, Created = DateTime.UtcNow, Updated = DateTime.UtcNow });
                }

                return;
            }

            existing.Data = data;
            existing.Updated = DateTime.UtcNow;
            CoreHub.ValueManager.Update(existing);
        }
    }
}
