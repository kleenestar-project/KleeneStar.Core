using KleeneStar.Core.WebDataImport;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The imports of the workspaces: their definitions, their runs and the schedule.
    /// </summary>
    public interface IImportManager : IComponentManager
    {
        /// <summary>Raised after an import was added.</summary>
        event EventHandler<ImportDefinition> ImportAdded;

        /// <summary>Raised after an import was changed.</summary>
        event EventHandler<ImportDefinition> ImportUpdated;

        /// <summary>Raised after an import was removed.</summary>
        event EventHandler<ImportDefinition> ImportRemoved;

        /// <summary>
        /// Returns the imports of a workspace.
        /// </summary>
        /// <param name="workspaceId">The workspace.</param>
        /// <returns>The imports.</returns>
        IReadOnlyList<ImportDefinition> GetImports(Guid workspaceId);

        /// <summary>
        /// Returns an import.
        /// </summary>
        /// <param name="id">The import.</param>
        /// <returns>The import, or null.</returns>
        ImportDefinition GetImport(Guid id);

        /// <summary>
        /// Checks an import.
        /// </summary>
        /// <param name="definition">The import.</param>
        /// <returns>The problems; empty when it can be saved.</returns>
        IReadOnlyList<ImportMessage> Validate(ImportDefinition definition);

        /// <summary>
        /// Adds an import and sets its next run.
        /// </summary>
        /// <param name="definition">The import.</param>
        void AddImport(ImportDefinition definition);

        /// <summary>
        /// Updates an import and sets its next run.
        /// </summary>
        /// <param name="definition">The import.</param>
        void UpdateImport(ImportDefinition definition);

        /// <summary>
        /// Removes an import. The objects it created stay.
        /// </summary>
        /// <param name="id">The import.</param>
        void RemoveImport(Guid id);

        /// <summary>
        /// Reads the source of an import, to show its columns.
        /// </summary>
        /// <param name="definition">The import.</param>
        /// <returns>The columns and rows.</returns>
        /// <exception cref="ImportException">The source cannot be read.</exception>
        ImportData Read(ImportDefinition definition);

        /// <summary>
        /// Runs an import now and waits for it.
        /// </summary>
        /// <param name="id">The import.</param>
        /// <param name="scheduled">Whether the schedule started it.</param>
        /// <returns>The run, or null when the import is gone or already running.</returns>
        ImportRun Run(Guid id, bool scheduled = false);

        /// <summary>
        /// Queues a run for the import worker.
        /// </summary>
        /// <param name="id">The import.</param>
        /// <param name="scheduled">Whether the schedule asks for it.</param>
        bool Queue(Guid id, bool scheduled = false, WebExpress.WebCore.WebMessage.IRequest requester = null);

        /// <summary>
        /// Queues the imports that are due.
        /// </summary>
        /// <param name="now">The current time (UTC).</param>
        void RunDue(DateTime now);

        /// <summary>
        /// Returns the latest runs of an import.
        /// </summary>
        /// <param name="id">The import.</param>
        /// <param name="count">How many.</param>
        /// <returns>The runs, newest first.</returns>
        IReadOnlyList<ImportRun> GetRuns(Guid id, int count = 10);
    }
}
