using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebEditor;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using SecurityLevelEntity = KleeneStar.Model.Entities.SecurityLevel;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Tests the search in all texts of an object (<see cref="WqlFulltext"/>,
    /// <see cref="ObjectFulltext"/>), its short form and the order by relevance.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWqlFulltext
    {
        private static readonly Guid WorkspaceId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4001");
        private static readonly Guid BaseClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4002");
        private static readonly Guid ServerClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4003");
        private static readonly Guid WorkflowId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4004");
        private static readonly Guid ReaderId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4011");
        private static readonly Guid SecretLevelId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4021");
        private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Tests that a text is found in every place that is searched and in no other, that both
        /// forms answer alike, and that memory and store agree.
        /// </summary>
        /// <param name="text">The text searched.</param>
        /// <param name="expected">The keys of the matches, blank for none.</param>
        [Theory]
        // the key, a part of it, and the title in any casing
        [InlineData("F-1", "F-1 F-10 F-11 F-12 F-13")]
        [InlineData("ALPHA", "F-1")]
        [InlineData("lph", "F-1")]
        // the words of the description, across the marks of the document, and not its markup
        [InlineData("beta words", "F-2")]
        [InlineData("children", "")]
        // an own and an inherited field, with an umlaut in another casing
        [InlineData("gamma", "F-3")]
        [InlineData("KÜHLRAUM", "F-4")]
        // the words of an editor document and of a workbook, also behind its preview
        [InlineData("delta", "F-5")]
        [InlineData("epsilon", "F-6")]
        [InlineData("lastcell", "F-6")]
        // the title of a target the reader may read, never of one they may not, nor its id
        [InlineData("Zeta target", "F-7 F-8 F-12")]
        [InlineData("hidden", "")]
        [InlineData("7C2E3041", "")]
        // a password, a truth value and a deactivated field are not searched
        [InlineData("s3cret", "")]
        [InlineData("true", "")]
        [InlineData("retired", "")]
        // a state by its name
        [InlineData("in review", "F-11")]
        // a value an object has kept from a class it no longer belongs to
        [InlineData("leftover", "")]
        [InlineData("nowhere at all", "")]
        public void Places(string text, string expected)
        {
            Seed(nameof(UnitTestWqlFulltext));
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
            var keys = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).Order().ToList();

            Assert.Equal(keys, Stored($"fulltext(\"{text}\")").Order());
            Assert.Equal(keys, Stored($"~ \"{text}\"").Order());
            Assert.Equal(keys, InMemory($"FullText('{text}')").Order());
            Assert.Equal(keys, InMemory($"~ '{text}'").Order());
        }

        /// <summary>
        /// Tests that both forms combine with other conditions, brackets and an order.
        /// </summary>
        /// <param name="wql">The statement; <c>#</c> stands for the beginning of either form.</param>
        /// <param name="expected">The keys of the matches in their order.</param>
        [Theory]
        [InlineData("# \"zeta\" order by Key", "F-12 F-7 F-8")]
        [InlineData("# \"zeta\" and Rack = \"gamma\"", "")]
        [InlineData("# \"zeta\" and Key = \"F-8\"", "F-8")]
        [InlineData("(# \"alpha\" or # \"gamma\") order by Key desc", "F-3 F-1")]
        [InlineData("# \"zeta\" and not # \"target\"", "")]
        [InlineData("# \"zeta\" and not Key = \"F-12\" order by Key desc take 1", "F-8")]
        [InlineData("not (# \"F-\") order by Key", "")]
        public void Combinations(string wql, string expected)
        {
            Seed(nameof(UnitTestWqlFulltext));
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
            var keys = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var call = System.Text.RegularExpressions.Regex.Replace(wql, "# (\"[^\"]*\")", "fulltext($1)");

            Assert.Equal(keys, Stored(wql.Replace('#', '~')));
            Assert.Equal(keys, Stored(call));
        }

        /// <summary>
        /// Tests that an empty text and any other call than one text are refused, in both
        /// languages, by either form.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="reason">The last part of the message key.</param>
        [Theory]
        [InlineData("fulltext(\"\")", "empty")]
        [InlineData("fulltext(\"  \")", "empty")]
        [InlineData("~ \"\"", "empty")]
        [InlineData("~ \"  \"", "empty")]
        [InlineData("Key = \"F-1\" and ~ ''", "empty")]
        [InlineData("fulltext()", "arguments")]
        [InlineData("fulltext(12)", "arguments")]
        [InlineData("fulltext(\"a\", \"b\")", "arguments")]
        public void Refusals(string wql, string reason)
        {
            Seed(nameof(UnitTestWqlFulltext));

            var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);
            var key = $"wql.fulltext.{reason}";

            Assert.True(statement.HasErrors);
            Assert.Equal($"kleenestar.core:{key}", statement.Error.Message);
            Assert.False(WqlFilter.TryValidate<ObjectEntity>(wql, out _));
            Assert.All(new[] { "en", "de" }, x => Assert.Contains($"{key}=", Translations(x)));
        }

        /// <summary>
        /// Tests that an object the reader may not read is found by nobody but one who may, and
        /// that no field takes the name of the predicate while a field may be named like the
        /// order.
        /// </summary>
        [Fact]
        public void HiddenObjectsAndNames()
        {
            Seed(nameof(UnitTestWqlFulltext));

            using (CoreHub.SessionManager.BeginIdentity(ReaderId))
            {
                Assert.Empty(Stored("~ \"hidden\""));

                using (CoreHub.SecurityLevelManager.BeginUnrestricted())
                {
                    // the object itself, and those that refer to it
                    Assert.Equal(["X-1", "F-9", "F-8"], Stored("~ \"hidden\""));
                }
            }

            Assert.Null(ObjectFieldAttributes.NameOf("Full text"));
            Assert.Equal("Relevance", ObjectFieldAttributes.NameOf("Relevance"));
        }

        /// <summary>
        /// Tests that a hit in the key or the title stands before one elsewhere, that hits of the
        /// same weight stand changed last first, and that this is the order of a statement that
        /// searches a text and names none.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys in their order.</param>
        [Theory]
        // F-12 has the word in its title, F-7 and F-8 in a field; F-8 changed after F-7
        [InlineData("~ \"zeta\"", "F-12 F-8 F-7")]
        [InlineData("~ \"zeta\" order by relevance", "F-12 F-8 F-7")]
        [InlineData("fulltext(\"zeta\") ORDER BY Relevance", "F-12 F-8 F-7")]
        // two texts found weigh more than one, wherever they are
        [InlineData("~ \"zeta\" or ~ \"Storage\"", "F-12 F-8 F-7 F-4")]
        [InlineData("Summary ~ \"zeta\" or Storage ~ \"Kühlraum\"", "F-12 F-4")]
        // an order that is named is kept
        [InlineData("~ \"zeta\" order by Updated", "F-7 F-8 F-12")]
        [InlineData("~ \"zeta\" order by Key", "F-12 F-7 F-8")]
        [InlineData("~ \"zeta\" order by Key desc", "F-8 F-7 F-12")]
        public void Relevance(string wql, string expected)
        {
            Seed(nameof(UnitTestWqlFulltext));
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);

            Assert.Equal(expected.Split(' '), Stored(wql));
        }

        /// <summary>
        /// Tests that a statement without a search in a text keeps the order it had, which is
        /// none.
        /// </summary>
        [Fact]
        public void OthersAreNotRanked()
        {
            Seed(nameof(UnitTestWqlFulltext));

            var plain = Parse("Key = \"F-1\" or Rack = \"gamma\"");
            var named = Parse("Summary ~ \"alpha\" order by Key");

            Assert.False(plain.IsRanked);
            Assert.Empty(plain.ToQuery(WqlQueryMode.Translatable).OrderBys);
            Assert.False(named.IsRanked);
            Assert.Single(named.ToQuery(WqlQueryMode.Translatable).OrderBys);
        }

        /// <summary>
        /// Tests that the target of a reference the reader may not read lifts no object above
        /// another.
        /// </summary>
        [Fact]
        public void HiddenTargetsDoNotRank()
        {
            Seed(nameof(UnitTestWqlFulltext));
            const string wql = "~ \"hidden\" or ~ \"plain\"";

            using (CoreHub.SessionManager.BeginIdentity(ReaderId))
            {
                // both hold "plain" in their title; F-10 changed last
                Assert.Equal(["F-10", "F-9"], Stored(wql));

                using (CoreHub.SecurityLevelManager.BeginUnrestricted())
                {
                    Assert.Equal(["F-9", "F-10", "F-8"], Stored(wql).Where(x => x != "X-1"));
                }
            }
        }

        /// <summary>
        /// Tests the search, the order and the pages on a migrated SQLite file, where the
        /// database computes them.
        /// </summary>
        [Fact]
        public void PagesOnSqlite()
        {
            var directory = Directory.CreateTempSubdirectory("kleenestar-fulltext-");

            CoreHubFixture.Initialize(nameof(PagesOnSqlite));
            var previous = ModelHub.DatabaseSettings;

            try
            {
                ModelHub.DatabaseSettings = new Model.Settings.DatabaseSettings
                {
                    Assembly = "KleeneStar.Model.Sqlite",
                    ConnectionString = $"Data Source={Path.Combine(directory.FullName, "fulltext.db")};Pooling=False"
                };

                using (var db = ModelHub.CreateDbContext())
                {
                    Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.Migrate(db.Database);
                    Fill(db);
                }

                using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
                var query = WqlWithin.CreateParser<ObjectEntity>().Parse("~ \"F-\" or ~ \"zeta\" or Summary ~ \"plain\"").ToQuery(WqlQueryMode.Translatable);
                var all = CoreHub.ObjectManager.GetObjects(query).Select(x => x.Key).ToList();
                var paged = Enumerable.Range(0, 5).SelectMany(x => CoreHub.ObjectManager.GetObjects(query.WithPaging(x * 3, 3)).Select(o => o.Key)).ToList();

                Assert.Equal(["F-12", "F-8", "F-7"], Stored("~ \"zeta\""));
                Assert.Equal(["F-4"], Stored("~ \"KÜHLRAUM\""));

                // F-12 has two of the texts in its title or key, F-10 and F-9 as well
                Assert.Equal(["F-12", "F-10", "F-9", "F-8", "F-7", "F-13", "F-11", "F-6", "F-5", "F-4", "F-3", "F-2", "F-1"], all);
                Assert.Equal(all, paged);
            }
            finally
            {
                ModelHub.DatabaseSettings = previous;
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Tests that the table of an overview, which holds its rows in memory, orders them by
        /// relevance until a column is chosen.
        /// </summary>
        /// <param name="wql">The advanced search.</param>
        /// <param name="expected">The keys in their order.</param>
        [Theory]
        [InlineData("~ \"zeta\"", "F-12 F-8 F-7")]
        [InlineData("Summary ~ \"zeta\" or Key = \"F-1\" order by relevance", "F-12 F-1")]
        [InlineData("Key = \"F-1\" or Key = \"F-2\"", "F-2 F-1")]
        public void Table(string wql, string expected)
        {
            Seed(nameof(UnitTestWqlFulltext));
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
            var request = CreateRequest(wql);
            var rows = RestApiObjectKindTable.Search(CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>()), request).ToList();

            Assert.Equal(expected.Split(' '), RestApiObjectKindTable.Order(rows, request).Select(x => x.Key));
        }

        /// <summary>
        /// Returns the keys of the objects the store answers a statement with, in their order.
        /// </summary>
        private static List<string> Stored(string wql)
        {
            var statement = Parse(wql);

            Assert.False(statement.HasErrors, $"{wql}: {statement.Error?.Message}");

            return [.. CoreHub.ObjectManager.GetObjects(statement.ToQuery(WqlQueryMode.Translatable)).Select(x => x.Key)];
        }

        /// <summary>
        /// Reads a statement with the fields of the classes, which the index manager of a host
        /// hands to a parser.
        /// </summary>
        private static IWqlStatement<ObjectEntity> Parse(string wql)
        {
            var parser = WqlWithin.CreateParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(CoreHub.FieldManager.GetFields(new Query<Model.Entities.Field>())))
            {
                parser.RegisterAttribute(attribute);
            }

            return parser.Parse(wql);
        }

        /// <summary>
        /// Returns the keys of the objects a statement selects of those read before.
        /// </summary>
        private static List<string> InMemory(string wql)
        {
            return [.. WqlFilter.Apply(wql, CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>()).ToList()).Select(x => x.Key)];
        }

        /// <summary>
        /// Reads the shipped texts of a language.
        /// </summary>
        private static string Translations(string language)
        {
            using var stream = typeof(KleeneStarApplication).Assembly.GetManifestResourceStream($"KleeneStar.Core.Internationalization.{language}");
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd();
        }

        /// <summary>
        /// Builds a request to a table carrying an advanced search.
        /// </summary>
        private static IRequest CreateRequest(string wql)
        {
            var features = new FeatureCollection();

            features.Set<IHttpRequestFeature>(new HttpRequestFeature
            {
                Method = "GET",
                Protocol = "HTTP/1.1",
                Scheme = "http",
                RawTarget = "/api/1/issues/F/table",
                QueryString = string.Empty,
                Headers = new HeaderDictionary { ["Host"] = "localhost", ["Accept-Language"] = "en" }
            });
            features.Set<IHttpConnectionFeature>(new HttpConnectionFeature { LocalIpAddress = System.Net.IPAddress.Loopback, RemoteIpAddress = System.Net.IPAddress.Loopback });
            features.Set<IHttpRequestIdentifierFeature>(new HttpRequestIdentifierFeature { TraceIdentifier = nameof(UnitTestWqlFulltext) });

            var request = new WebExpress.WebCore.WebMessage.HttpContext(features, null!).Request;

            request.AddParameter(new Parameter("wql", wql, ParameterScope.Parameter));

            return request;
        }

        /// <summary>
        /// Seeds the database once.
        /// </summary>
        private static void Seed(string connection)
        {
            CoreHubFixture.Initialize(connection);

            using var db = CoreHubFixture.CreateDbContext(connection);

            if (!db.Workspaces.Any(x => x.Id == WorkspaceId))
            {
                Fill(db);
            }
        }

        /// <summary>
        /// Writes objects of the class Server, which inherits the field Storage, each holding a
        /// word in one place. F-1 changed first, every further one a minute later.
        /// </summary>
        private static void Fill(KleeneStarDbContext db)
        {
            db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", UserName = "reader", Email = "reader@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "F", Name = "Fulltext" });

            var category = new StatusCategory { Id = Guid.NewGuid(), Name = "Working" };
            var review = new Status { Id = Guid.NewGuid(), Name = "In Review", ClassId = ServerClassId, CategoryId = category.Id };
            var otherClassId = Guid.NewGuid();

            db.Classes.Add(new Model.Entities.Class { Id = BaseClassId, Name = "Item", WorkspaceId = WorkspaceId, AccessModifier = AccessModifier.Public });
            db.Classes.Add(new Model.Entities.Class { Id = otherClassId, Name = "Other", WorkspaceId = WorkspaceId });
            db.Classes.Add(new Model.Entities.Class { Id = ServerClassId, Name = "Server", WorkspaceId = WorkspaceId, InheritedId = BaseClassId });
            db.StatusCategories.Add(category);
            db.Statuses.Add(review);
            db.Workflows.Add(new Workflow
            {
                Id = WorkflowId,
                Name = "Flow",
                ClassId = ServerClassId,
                State = WorkflowState.Active,
                WorkflowStatuses = [new WorkflowStatus { StatusId = review.Id, IsStart = true }]
            });

            // a level that names no group is closed to everyone
            db.SecurityLevels.Add(new SecurityLevelEntity { Id = SecretLevelId, Name = "Secret", ClassId = ServerClassId });

            Guid Field(string name, FieldType type, Guid classId, FieldState state = FieldState.Active)
            {
                var field = new Model.Entities.Field
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    FieldType = type,
                    ClassId = classId,
                    State = state,
                    AccessModifier = AccessModifier.Public,
                    WorkflowId = type == FieldType.Workflow ? WorkflowId : null
                };

                db.Fields.Add(field);

                return field.Id;
            }

            var storage = Field("Storage", FieldType.Text, BaseClassId);
            var rack = Field("Rack", FieldType.Text, ServerClassId);
            var notes = Field("Notes", FieldType.RichText, ServerClassId);
            var sheet = Field("Sheet", FieldType.RichText, ServerClassId);
            var host = Field("Host", FieldType.Reference, ServerClassId);
            var chain = Field("Chain", FieldType.CascadingReference, ServerClassId);
            var password = Field("Password", FieldType.Password, ServerClassId);
            var active = Field("Active", FieldType.Boolean, ServerClassId);
            var old = Field("Old", FieldType.Text, ServerClassId, FieldState.Archived);
            var state = Field("State", FieldType.Workflow, ServerClassId);
            var foreign = Field("Foreign", FieldType.Text, otherClassId);
            var number = 0;

            Guid Object(string key, string summary, string description = null, Guid? level = null)
            {
                var id = Guid.NewGuid();

                db.Objects.Add(new ObjectEntity(id)
                {
                    Key = key,
                    Summary = summary,
                    Description = description,
                    WorkspaceId = WorkspaceId,
                    ClassId = ServerClassId,
                    SecurityLevelId = level,
                    Created = Now,
                    Updated = Now.AddMinutes(number++)
                });

                return id;
            }

            void Value(Guid objectId, Guid fieldId, string data)
            {
                db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = objectId, FieldId = fieldId, Data = data });
            }

            var cells = string.Join(",", Enumerable.Range(1, 400).Select(x => $"\"A{x}\":{{\"v\":\"filler {x}\"}}"));

            Object("F-1", "The Alpha machine");
            Object("F-2", "Two", """{"version":1,"doc":{"type":"doc","children":[{"type":"p","attrs":{},"children":[{"type":"text","text":"be","marks":{"bold":true}},{"type":"text","text":"ta words","marks":{}}]}]}}""");
            Value(Object("F-3", "Three"), rack, "Gamma");
            Value(Object("F-4", "Four"), storage, "Storage Kühlraum");
            Value(Object("F-5", "Five"), notes, EditorState.FromText("some delta notes"));
            Value(Object("F-6", "Six"), sheet, """{"version":1,"sheets":[{"name":"S","rowCount":500,"colCount":4,"cells":{"B1":{"v":"Epsilon"},""" + cells + ""","A450":{"v":"lastcell"}}}]}""");

            var seven = Object("F-7", "Seven");
            var eight = Object("F-8", "Eight");
            var nine = Object("F-9", "Nine plain");
            var ten = Object("F-10", "Ten plain");
            var eleven = Object("F-11", "Eleven");
            var target = Object("F-12", "Zeta target");
            var last = Object("F-13", "Thirteen");
            var hidden = Object("X-1", "Hidden host", level: SecretLevelId);

            Value(seven, host, target.ToString());
            Value(eight, chain, $"{hidden};{target}");
            Value(nine, host, hidden.ToString());
            Value(ten, password, "s3cret");
            Value(ten, active, "true");
            Value(ten, old, "retired");
            Value(eleven, state, "in_review");
            Value(last, foreign, "leftover");

            db.SaveChanges();
        }
    }
}
