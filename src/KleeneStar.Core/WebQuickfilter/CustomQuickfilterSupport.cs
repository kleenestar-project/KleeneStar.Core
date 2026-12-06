using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebIndex;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// Adds the quickfilters a user defined to the bar of a view and applies them to its query.
    /// </summary>
    /// <remarks>
    /// Every view wires custom quickfilters in the same two places — the quickfilter endpoint that
    /// fills the bar and the table endpoint that answers with the rows — so both halves live here
    /// rather than being written out per view. Adding a further view is then a matter of calling
    /// <see cref="Items"/> and <see cref="Apply"/> with that view's key.
    /// </remarks>
    public static class CustomQuickfilterSupport
    {
        /// <summary>
        /// The character that separates the key of a view from the tab its filters belong to.
        /// </summary>
        public const char TabSeparator = '.';

        /// <summary>
        /// Returns the key the filters of the view the request addresses are stored under: the
        /// key of the view, narrowed to the tab the request names.
        /// </summary>
        /// <remarks>
        /// Every tab of an overview or an insight keeps quickfilters of its own. A tab template
        /// renders once and is instantiated per tab, so the bar, its dialogs and the data services
        /// of a pane learn their tab as the <c>v</c> parameter (<see cref="TabQuickbarScope"/>);
        /// the filters of the tab are then stored under <c>{viewKey}.{tab id}</c>. A request that
        /// names no tab - a surface outside a tab strip - keeps the key of the view. The tab id
        /// only narrows the key: what a caller may see, define and change is decided as before.
        /// </remarks>
        /// <param name="viewKey">The key of the view.</param>
        /// <param name="request">The request that may name a tab.</param>
        /// <returns>The key of the tab, or the key of the view when the request names no tab.</returns>
        public static string TabViewKey(string viewKey, IRequest request)
        {
            var value = request?.GetParameter(TabQuickbarScope.TabParameter)?.Value;

            return !string.IsNullOrWhiteSpace(viewKey) && Guid.TryParse(value, out var tabId) && tabId != Guid.Empty
                ? $"{viewKey}{TabSeparator}{tabId:D}"
                : viewKey;
        }

        /// <summary>
        /// Returns the key of the view a tab key was formed from.
        /// </summary>
        /// <param name="viewKey">A key as stored, with or without a tab.</param>
        /// <returns>The key without its tab.</returns>
        public static string BaseViewKey(string viewKey)
        {
            var index = viewKey?.LastIndexOf(TabSeparator) ?? -1;

            return index >= 0 && Guid.TryParse(viewKey[(index + 1)..], out _)
                ? viewKey[..index]
                : viewKey;
        }

        /// <summary>
        /// Returns the stored quickfilters of a view as items for its bar.
        /// </summary>
        /// <param name="viewKey">The view whose bar is being filled.</param>
        /// <param name="contextKey">
        /// The context that narrows the view, or null for a view that exists only once.
        /// </param>
        /// <param name="request">The request the bar is rendered for.</param>
        /// <returns>
        /// The items to append after the view's own chips. Empty when the user has defined none.
        /// </returns>
        public static IEnumerable<RestApiQuickfilterItem> Items(string viewKey, string contextKey, IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            foreach (var filter in CoreHub.CustomQuickfilterManager.GetVisibleCustomQuickfilters(viewKey, contextKey, identityId))
            {
                yield return ToItem(filter);
            }
        }

        /// <summary>
        /// Describes a stored filter as an item of the bar.
        /// </summary>
        /// <remarks>
        /// The item is marked as user-defined and carries its expression, which is what lets the
        /// client offer it for editing and prefill the editor with what was stored.
        /// </remarks>
        /// <param name="filter">The stored filter.</param>
        /// <returns>The item.</returns>
        private static RestApiQuickfilterItem ToItem(CustomQuickfilter filter)
        {
            return new RestApiQuickfilterItem()
            {
                Id = filter.FilterId,
                // the name is what the user typed, so it is offered as written rather than
                // resolved as a translation key
                Name = filter.Name,
                // a shared filter is marked, because the bar otherwise gives no clue why a chip
                // the user never created is being offered
                Icon = filter.Shared ? new IconUsers() : new IconFilter(),
                Custom = true,
                Criteria = filter.Query
            };
        }

        /// <summary>
        /// Stores a filter the user defined in the bar's editor.
        /// </summary>
        /// <param name="payload">The values the client supplied.</param>
        /// <param name="viewKey">The view the filter belongs to.</param>
        /// <param name="contextKey">
        /// The context that narrows the view, or null for a view that exists only once.
        /// </param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The stored filter as an item.</returns>
        /// <exception cref="RestApiRefusal">
        /// The filter carries no label or no expression, or nobody is signed in. The dialog shows
        /// the message; answering null instead would read as an endpoint that creates no filters.
        /// </exception>
        public static RestApiQuickfilterItem Create(RestApiQuickfilterPayload payload, string viewKey, string contextKey, IRequest request)
        {
            Demand(payload, request);

            // a filter is its author's, and nobody is no author: the owner is a required
            // reference, which an empty id would break
            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (ownerId == Guid.Empty)
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:quickfilter.refused.signin"));
            }

            var now = DateTime.UtcNow;
            var filter = new CustomQuickfilter(Guid.NewGuid())
            {
                Name = payload.Name.Trim(),
                Query = payload.Criteria,
                ViewKey = viewKey,
                ContextKey = string.IsNullOrWhiteSpace(contextKey) ? null : contextKey,
                OwnerId = ownerId,
                Shared = ReadShared(request),
                Created = now,
                Updated = now
            };

            CoreHub.CustomQuickfilterManager.Add(filter);

            return ToItem(filter);
        }

        /// <summary>
        /// Stores a filter the user defined in the bar's editor, after checking that its expression
        /// can be evaluated against the type the view lists.
        /// </summary>
        /// <remarks>
        /// A stored expression that does not parse is skipped wherever it is applied, so the chip
        /// would select nothing without saying why; it is refused while the author is still in the
        /// dialog instead.
        /// </remarks>
        /// <typeparam name="TIndexItem">The type the view lists.</typeparam>
        /// <param name="payload">The values the client supplied.</param>
        /// <param name="viewKey">The view the filter belongs to.</param>
        /// <param name="contextKey">The context that narrows the view, or null for a view that exists only once.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The stored filter as an item.</returns>
        /// <exception cref="RestApiRefusal">The filter lacks a label or an expression, the expression is invalid, or nobody is signed in.</exception>
        public static RestApiQuickfilterItem Create<TIndexItem>(RestApiQuickfilterPayload payload, string viewKey, string contextKey, IRequest request)
            where TIndexItem : IIndexItem
        {
            Demand(payload, request);
            DemandValid<TIndexItem>(payload.Criteria, request);

            return Create(payload, viewKey, contextKey, request);
        }

        /// <summary>
        /// Refuses a new filter without a label or an expression.
        /// </summary>
        /// <param name="payload">The values the client supplied.</param>
        /// <param name="request">The request whose language the message is written in.</param>
        /// <exception cref="RestApiRefusal">The label or the expression is missing.</exception>
        private static void Demand(RestApiQuickfilterPayload payload, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(payload?.Name))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:quickfilter.refused.name"));
            }

            if (string.IsNullOrWhiteSpace(payload.Criteria))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:quickfilter.refused.query"));
            }
        }

        /// <summary>
        /// Refuses an expression that cannot be evaluated against the type the view lists.
        /// </summary>
        /// <typeparam name="TIndexItem">The type the view lists.</typeparam>
        /// <param name="wql">The expression; blank is left to the caller.</param>
        /// <param name="request">The request whose language the message is written in.</param>
        /// <exception cref="RestApiRefusal">The expression does not parse or names what the type does not have.</exception>
        public static void DemandValid<TIndexItem>(string wql, IRequest request)
            where TIndexItem : IIndexItem
        {
            if (!string.IsNullOrWhiteSpace(wql) && !WqlFilter.TryValidate<TIndexItem>(wql, out var error))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:quickfilter.refused.invalid", error));
            }
        }

        /// <summary>
        /// Reads whether the filter is to be offered to everyone.
        /// </summary>
        /// <remarks>
        /// The framework's filter payload has no field for this, and its deserializer drops what it
        /// does not know, so the flag is picked out of the same body here rather than travelling in
        /// an address or a second request.
        /// </remarks>
        /// <param name="request">The request carrying the body.</param>
        /// <returns>True when the body asks for a shared filter.</returns>
        private static bool ReadShared(IRequest request)
        {
            if (request is not Request typed || typed.Content is null || typed.Content.Length == 0)
            {
                return false;
            }

            try
            {
                using var document = JsonDocument.Parse(Encoding.UTF8.GetString(typed.Content));

                if (!document.RootElement.TryGetProperty("shared", out var shared))
                {
                    return false;
                }

                return shared.ValueKind switch
                {
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    // a checkbox reports the html default rather than a boolean
                    JsonValueKind.String => shared.GetString()?.Trim().ToLowerInvariant() is "on" or "true" or "1" or "yes",
                    _ => false
                };
            }
            catch
            {
                // a body that does not parse says nothing about sharing
                return false;
            }
        }

        /// <summary>
        /// Returns the record the edit dialog of a filter loads.
        /// </summary>
        /// <remarks>
        /// The framework's own record carries what every filter has; this one adds whether the
        /// filter is shared, so the dialog shows the switch as it stands and sending the record
        /// back unchanged does not quietly un-share it.
        /// </remarks>
        /// <param name="filterId">The chip id the client reported.</param>
        /// <param name="viewKey">The view the filter must belong to.</param>
        /// <returns>The record, or null when the id denotes none of this view's.</returns>
        public static object Read(string filterId, string viewKey)
        {
            return ToRecord(Resolve(filterId, viewKey));
        }

        /// <summary>
        /// Returns the record the edit dialog of a filter loads, provided the caller sees the
        /// filter: a shared one is everybody's to read, a private one its author's only.
        /// </summary>
        /// <param name="filterId">The chip id the client reported.</param>
        /// <param name="viewKey">The view the filter must belong to.</param>
        /// <param name="request">The request identifying the caller.</param>
        /// <returns>The record, or null when there is no such filter here or it is not the caller's to see.</returns>
        public static object Read(string filterId, string viewKey, IRequest request)
        {
            var filter = Resolve(filterId, viewKey);

            return filter is not null && (filter.Shared || IsAuthor(filter, request))
                ? ToRecord(filter)
                : null;
        }

        /// <summary>
        /// Changes a filter the user defined, provided the caller may change it.
        /// </summary>
        /// <param name="payload">The values the client supplied.</param>
        /// <param name="viewKey">The view the filter must belong to.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="mayChangeShared">
        /// Decides whether a caller who is not the author may change a shared filter of the view,
        /// for example whoever may arrange its tabs.
        /// </param>
        /// <returns>The changed filter as an item.</returns>
        /// <exception cref="RestApiRefusal">There is no such filter here, or it is not the caller's to change.</exception>
        public static RestApiQuickfilterItem Update(RestApiQuickfilterPayload payload, string viewKey, IRequest request, Func<IRequest, bool> mayChangeShared)
        {
            DemandChange(Resolve(payload?.Id, viewKey), request, mayChangeShared);

            return Update(payload, viewKey, request);
        }

        /// <summary>
        /// Changes a filter the user defined, provided the caller may change it and a new
        /// expression can be evaluated against the type the view lists.
        /// </summary>
        /// <typeparam name="TIndexItem">The type the view lists.</typeparam>
        /// <param name="payload">The values the client supplied.</param>
        /// <param name="viewKey">The view the filter must belong to.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="mayChangeShared">
        /// Decides whether a caller who is not the author may change a shared filter of the view.
        /// </param>
        /// <returns>The changed filter as an item.</returns>
        /// <exception cref="RestApiRefusal">There is no such filter here, it is not the caller's to change, or the new expression is invalid.</exception>
        public static RestApiQuickfilterItem Update<TIndexItem>(RestApiQuickfilterPayload payload, string viewKey, IRequest request, Func<IRequest, bool> mayChangeShared)
            where TIndexItem : IIndexItem
        {
            DemandChange(Resolve(payload?.Id, viewKey), request, mayChangeShared);
            DemandValid<TIndexItem>(payload.Criteria, request);

            return Update(payload, viewKey, request);
        }

        /// <summary>
        /// Removes a filter the user defined, provided the caller may change it.
        /// </summary>
        /// <param name="filterId">The chip id the client reported.</param>
        /// <param name="viewKey">The view the filter must belong to.</param>
        /// <param name="request">The request identifying the caller.</param>
        /// <param name="mayChangeShared">
        /// Decides whether a caller who is not the author may remove a shared filter of the view.
        /// </param>
        /// <returns>True when the filter was removed.</returns>
        /// <exception cref="RestApiRefusal">There is no such filter here, or it is not the caller's to remove.</exception>
        public static bool Delete(string filterId, string viewKey, IRequest request, Func<IRequest, bool> mayChangeShared)
        {
            DemandChange(Resolve(filterId, viewKey), request, mayChangeShared);

            return Delete(filterId, viewKey, request);
        }

        /// <summary>
        /// Refuses a change of a filter that is gone or not the caller's to change.
        /// </summary>
        /// <param name="filter">The filter, already resolved within the view, or null.</param>
        /// <param name="request">The request identifying the caller.</param>
        /// <param name="mayChangeShared">Decides for a shared filter of somebody else.</param>
        /// <exception cref="RestApiRefusal">The filter is gone, or the caller may not change it.</exception>
        private static void DemandChange(CustomQuickfilter filter, IRequest request, Func<IRequest, bool> mayChangeShared)
        {
            if (filter is null)
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:quickfilter.refused.missing"));
            }

            if (!MayChange(filter, request, mayChangeShared))
            {
                throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:quickfilter.refused.change"));
            }
        }

        /// <summary>
        /// Decides whether the caller may change or remove a filter.
        /// </summary>
        /// <remarks>
        /// A filter is its author's. A shared one may also be changed by whoever the view lets
        /// tidy up what is offered to everybody; a private one nobody else sees is left to its
        /// author alone.
        /// </remarks>
        /// <param name="filter">The filter, already resolved within the view.</param>
        /// <param name="request">The request identifying the caller.</param>
        /// <param name="mayChangeShared">Decides for a shared filter of somebody else.</param>
        /// <returns>True when the caller may change the filter.</returns>
        private static bool MayChange(CustomQuickfilter filter, IRequest request, Func<IRequest, bool> mayChangeShared)
        {
            return filter is not null
                && (IsAuthor(filter, request) || (filter.Shared && (mayChangeShared?.Invoke(request) ?? false)));
        }

        /// <summary>
        /// Determines whether the caller wrote the filter.
        /// </summary>
        /// <param name="filter">The filter.</param>
        /// <param name="request">The request identifying the caller.</param>
        /// <returns>True when the caller is a signed-in account and the author of the filter.</returns>
        private static bool IsAuthor(CustomQuickfilter filter, IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            return identityId != Guid.Empty && filter.OwnerId == identityId;
        }

        /// <summary>
        /// Describes a stored filter as the record the edit dialog loads.
        /// </summary>
        /// <param name="filter">The filter, or null.</param>
        /// <returns>The record, or null without a filter.</returns>
        private static object ToRecord(CustomQuickfilter filter)
        {
            if (filter is null)
            {
                return null;
            }

            return new
            {
                id = filter.FilterId,
                name = filter.Name,
                criteria = filter.Query,
                shared = filter.Shared
            };
        }

        /// <summary>
        /// Changes a filter the user defined.
        /// </summary>
        /// <remarks>
        /// The view a filter belongs to and its owner are not taken from the payload, so an edit
        /// cannot move a filter into another bar or hand it to somebody else. Sharing is read from
        /// the body the same way it is on creation, so the switch in the dialog takes effect in
        /// both directions.
        /// </remarks>
        /// <param name="payload">The values the client supplied.</param>
        /// <param name="viewKey">The view the filter must belong to.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The changed filter as an item.</returns>
        /// <exception cref="RestApiRefusal">There is no such filter here.</exception>
        public static RestApiQuickfilterItem Update(RestApiQuickfilterPayload payload, string viewKey, IRequest request)
        {
            var filter = Resolve(payload?.Id, viewKey)
                ?? throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:quickfilter.refused.missing"));

            if (!string.IsNullOrWhiteSpace(payload.Name))
            {
                filter.Name = payload.Name.Trim();
            }

            if (!string.IsNullOrWhiteSpace(payload.Criteria))
            {
                filter.Query = payload.Criteria;
            }

            filter.Shared = ReadShared(request);

            CoreHub.CustomQuickfilterManager.Update(filter);

            return ToItem(filter);
        }

        /// <summary>
        /// Removes a filter the user defined.
        /// </summary>
        /// <param name="filterId">The chip id the client reported.</param>
        /// <param name="viewKey">The view the filter must belong to.</param>
        /// <param name="request">The request whose language a refusal is written in.</param>
        /// <returns>True when the filter was removed.</returns>
        /// <exception cref="RestApiRefusal">There is no such filter here.</exception>
        public static bool Delete(string filterId, string viewKey, IRequest request = null)
        {
            var filter = Resolve(filterId, viewKey)
                ?? throw new RestApiRefusal(I18N.Translate(request, "kleenestar.core:quickfilter.refused.missing"));

            CoreHub.CustomQuickfilterManager.Remove(filter.Id);

            return true;
        }

        /// <summary>
        /// Returns the stored filter a chip id denotes, provided it belongs to the view.
        /// </summary>
        /// <param name="filterId">The chip id the client reported.</param>
        /// <param name="viewKey">The view the filter must belong to.</param>
        /// <returns>The filter, or null when the id denotes none of this view's.</returns>
        private static CustomQuickfilter Resolve(string filterId, string viewKey)
        {
            var id = CustomQuickfilter.ParseFilterId(filterId);

            if (id is null)
            {
                return null;
            }

            var filter = CoreHub.CustomQuickfilterManager.GetCustomQuickfilter(id.Value);

            return filter is not null && string.Equals(filter.ViewKey, viewKey, StringComparison.OrdinalIgnoreCase)
                ? filter
                : null;
        }

        /// <summary>
        /// Applies the stored quickfilters among the active chips to a query.
        /// </summary>
        /// <remarks>
        /// The filters are composed onto the running query rather than replacing it, so a stored
        /// filter combines with the view's own chips and with the search term instead of discarding
        /// them. A filter whose expression no longer parses is skipped: the view stays usable and
        /// the remaining chips keep working, which matters because the expression was typed by hand
        /// and the fields it names can be removed later.
        /// </remarks>
        /// <typeparam name="TIndexItem">The type the view lists.</typeparam>
        /// <param name="filters">The quickfilter ids reported as active.</param>
        /// <param name="query">The query to narrow.</param>
        /// <param name="viewKey">The view the filters must belong to.</param>
        /// <returns>The narrowed query.</returns>
        public static IQuery<TIndexItem> Apply<TIndexItem>(IEnumerable<string> filters, IQuery<TIndexItem> query, string viewKey)
            where TIndexItem : IIndexItem
        {
            foreach (var predicate in Predicates<TIndexItem>(filters, viewKey))
            {
                query = query.Where(predicate);
            }

            return query;
        }

        /// <summary>
        /// Applies the stored quickfilters among the active chips to a materialized sequence.
        /// </summary>
        /// <remarks>
        /// Views that answer from memory rather than from a query — because their rows are composed
        /// from several sources — narrow the sequence instead. The stored expression is the same
        /// one either way, only compiled here rather than handed to the query. An item the condition
        /// cannot be asked of (a text operator on a field that is null) does not match instead of
        /// failing the whole view (<see cref="WqlFilter.Apply{TIndexItem}(Expression{Func{TIndexItem, bool}}, IEnumerable{TIndexItem})"/>).
        /// </remarks>
        /// <typeparam name="TIndexItem">The type the view lists.</typeparam>
        /// <param name="filters">The quickfilter ids reported as active.</param>
        /// <param name="items">The sequence to narrow.</param>
        /// <param name="viewKey">The view the filters must belong to.</param>
        /// <returns>The narrowed sequence.</returns>
        public static IEnumerable<TIndexItem> Apply<TIndexItem>(IEnumerable<string> filters, IEnumerable<TIndexItem> items, string viewKey)
            where TIndexItem : IIndexItem
        {
            foreach (var predicate in Predicates<TIndexItem>(filters, viewKey))
            {
                items = WqlFilter.Apply(predicate, items);
            }

            return items;
        }

        /// <summary>
        /// Returns the conditions of the stored quickfilters among the active chips.
        /// </summary>
        /// <remarks>
        /// A filter of another view is skipped even when its id is passed in, because its
        /// expression names fields this type does not have.
        /// </remarks>
        /// <typeparam name="TIndexItem">The type the view lists.</typeparam>
        /// <param name="filters">The quickfilter ids reported as active.</param>
        /// <param name="viewKey">The view the filters must belong to.</param>
        /// <returns>One condition per applicable filter.</returns>
        private static IEnumerable<Expression<Func<TIndexItem, bool>>> Predicates<TIndexItem>(IEnumerable<string> filters, string viewKey)
            where TIndexItem : IIndexItem
        {
            foreach (var filterId in filters ?? [])
            {
                var id = CustomQuickfilter.ParseFilterId(filterId);

                if (id is null)
                {
                    continue;
                }

                var filter = CoreHub.CustomQuickfilterManager.GetCustomQuickfilter(id.Value);

                if (filter is null || !string.Equals(filter.ViewKey, viewKey, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var predicate = Compile<TIndexItem>(filter.Query);

                if (predicate is not null)
                {
                    yield return predicate;
                }
            }
        }

        /// <summary>
        /// Turns a WQL expression into a condition.
        /// </summary>
        /// <remarks>
        /// The board filters compile the same way (<see cref="WqlFilter"/>), so a stored
        /// expression means the same thing wherever it is applied.
        /// </remarks>
        /// <typeparam name="TIndexItem">The type the view lists.</typeparam>
        /// <param name="wql">The expression to compile.</param>
        /// <returns>
        /// The condition, or null when the expression is empty, carries none, or no longer parses.
        /// </returns>
        private static Expression<Func<TIndexItem, bool>> Compile<TIndexItem>(string wql)
            where TIndexItem : IIndexItem
        {
            return WqlFilter.Compile<TIndexItem>(wql);
        }
    }
}
