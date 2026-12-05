using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebDashboard
{
    /// <summary>
    /// What the endpoints of the boards share about widgets: the add menu, and the content of
    /// one widget, which the client asks for with a <c>POST</c> to the board's own address.
    /// </summary>
    /// <remarks>
    /// Asking the board rather than an endpoint of its own keeps the widget inside the board:
    /// the address names the workspace and kind or the insight, the tab the board belongs to,
    /// and the endpoint checks the reader the way its <c>GET</c> does. The board's endpoint
    /// only says which place it stands for (<see cref="DashboardWidgetContext"/>).
    /// </remarks>
    public static class DashboardWidgetApi
    {
        /// <summary>
        /// The JSON options of the content: camel case, and members without a value left out.
        /// </summary>
        private static readonly JsonSerializerOptions _options = new(JsonApi.JsonOptions)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Returns the widget types the add menu of a board offers.
        /// </summary>
        /// <returns>One entry per widget of the catalog, in its order.</returns>
        public static IEnumerable<RestApiDashboardAvailableWidget> AvailableWidgets()
        {
            return CoreHub.DashboardWidgetManager.Widgets
                .Select(x => new RestApiDashboardAvailableWidget { Id = x.Key });
        }

        /// <summary>
        /// Answers the content of the widget a request asks for.
        /// </summary>
        /// <param name="request">
        /// The request, whose body carries <c>{ "type": "…", "params": { … } }</c>.
        /// </param>
        /// <param name="contextFactory">
        /// Builds the context of the board from the widget's settings, or answers
        /// <see langword="null"/> when the board is not there or not readable.
        /// </param>
        /// <returns>The content, as JSON.</returns>
        /// <remarks>
        /// The body may carry <c>"offset"</c>, the first entry of the page a list widget is asked
        /// for; it is handed on as <see cref="DashboardWidgetContext.Offset"/>.
        /// </remarks>
        public static IResponse Load(IRequest request, Func<IReadOnlyDictionary<string, string>, DashboardWidgetContext> contextFactory)
        {
            var body = JsonApi.Read<DashboardWidgetRequest>(request);
            var widget = CoreHub.DashboardWidgetManager.Get(body?.Type);

            if (widget is null)
            {
                return new ResponseNotFound();
            }

            var context = contextFactory?.Invoke(Settings(body.Params));

            if (context is null)
            {
                return new ResponseNotFound();
            }

            context = widget.FiltersObjects
                ? context.WithQuery(body.Offset, body.Search, body.Wql, body.Filters)
                : context.WithOffset(body.Offset);

            DashboardWidgetData data;

            try
            {
                data = widget.Load(context) ?? new DashboardWidgetData();
            }
            catch (Exception ex)
            {
                // one widget that fails must not take the board down: it says so in its card
                CoreHub.HttpServerContext?.Log?.Exception(ex);
                data = DashboardWidgetData.Failure(context.Translate("kleenestar.core:dashboard.widget.failed"));
            }

            return new ResponseOK { Content = JsonSerializer.SerializeToUtf8Bytes(data, _options) }
                .AddHeaderContentType("application/json");
        }

        /// <summary>
        /// Turns the settings of the body into texts; the client keeps every setting as a text,
        /// but a value written by hand may be a number or a flag.
        /// </summary>
        /// <param name="parameters">The settings of the body.</param>
        /// <returns>The settings as texts.</returns>
        private static Dictionary<string, string> Settings(Dictionary<string, JsonElement> parameters)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (key, value) in parameters ?? [])
            {
                result[key] = value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Null or JsonValueKind.Undefined => null,
                    _ => value.GetRawText()
                };
            }

            return result;
        }

        /// <summary>
        /// The body of a request for the content of a widget.
        /// </summary>
        private sealed class DashboardWidgetRequest
        {
            /// <summary>
            /// Gets or sets the type id of the widget.
            /// </summary>
            public string Type { get; set; }

            /// <summary>
            /// Gets or sets the settings of the widget.
            /// </summary>
            public Dictionary<string, JsonElement> Params { get; set; }

            /// <summary>
            /// Gets or sets the first entry of the page a list widget is asked for.
            /// </summary>
            public int Offset { get; set; }

            /// <summary>
            /// Gets or sets the plain search term entered above the board.
            /// </summary>
            public string Search { get; set; }

            /// <summary>
            /// Gets or sets the advanced search expression entered above the board.
            /// </summary>
            public string Wql { get; set; }

            /// <summary>
            /// Gets or sets the selected quickfilter identifiers of the board.
            /// </summary>
            public IReadOnlyList<string> Filters { get; set; }
        }
    }
}
