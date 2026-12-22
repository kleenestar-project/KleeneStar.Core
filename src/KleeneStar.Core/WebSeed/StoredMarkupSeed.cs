using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WebExpress.WebUI.WebEditor;

namespace KleeneStar.Core.WebSeed
{
    /// <summary>
    /// Converts comments and descriptions stored as markup into documents of the editor.
    /// </summary>
    /// <remarks>
    /// Comments used to be stored as the markup the composer sent, and the first home pages were
    /// written as markup. Nothing interprets a stored text as markup anymore, so what is left of
    /// it is converted once. A text written since then never starts with a tag
    /// (<see cref="WebControl.ProseText.ForStorage"/> stores it as a document), so the seed finds
    /// nothing to do afterwards and is safe on every start. Neither the change date nor the
    /// history of a record is touched, since what it says stays the same.
    /// </remarks>
    public sealed class StoredMarkupSeed : IDatabaseSeed
    {
        /// <summary>
        /// Gets the key the seed is logged under.
        /// </summary>
        public string Key => "kleenestar.core.markup";

        /// <summary>
        /// Gets the position of the seed: after the seeds that recognise their own earlier texts.
        /// </summary>
        public int Order => 900;

        /// <summary>
        /// Converts what is stored as markup.
        /// </summary>
        /// <param name="db">The database context.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public async Task SeedAsync(KleeneStarDbContext db)
        {
            await foreach (var comments in Pages(db, db.Comments.Where(x => x.Content.StartsWith("<"))))
            {
                comments.ForEach(x => x.Content = EditorState.FromHtml(x.Content));
            }

            await foreach (var objects in Pages(db, db.Objects.Where(x => x.Description != null && x.Description.StartsWith("<"))))
            {
                objects.ForEach(x => x.Description = EditorState.FromHtml(x.Description));
            }

            await foreach (var drafts in Pages(db, db.ObjectDrafts.Where(x => x.Description != null && x.Description.StartsWith("<"))))
            {
                drafts.ForEach(x => x.Description = EditorState.FromHtml(x.Description));
            }
        }

        /// <summary>
        /// Reads the matching records in pages and saves each page the caller converted, so a
        /// large database is never tracked as a whole.
        /// </summary>
        /// <typeparam name="TEntity">The type of the records.</typeparam>
        /// <param name="db">The database context.</param>
        /// <param name="matching">The records still stored as markup.</param>
        /// <returns>The pages.</returns>
        private static async IAsyncEnumerable<List<TEntity>> Pages<TEntity>(KleeneStarDbContext db, IQueryable<TEntity> matching)
            where TEntity : class
        {
            while (await matching.Take(500).ToListAsync() is { Count: > 0 } page)
            {
                yield return page;

                await db.SaveChangesAsync();
                db.ChangeTracker.Clear();
            }
        }
    }
}
