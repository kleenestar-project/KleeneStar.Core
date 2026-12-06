using KleeneStar.Core.WebRestApi;
using System.Text;
using System.Text.Json.Nodes;
using WebExpress.WebCore.WebMessage;
using static KleeneStar.Core.WebRestApi.SprintBurndown;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests the measured burndown of a sprint (<see cref="SprintBurndown"/>): one point per
    /// completed item at the moment it was completed, the daily values read off those points,
    /// and the overview of the framework rewritten with them.
    /// </summary>
    public class UnitTestSprintBurndown
    {
        private static readonly DateTime Start = new(2030, 3, 4, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Every completed item is a point of its own, in time order, the remaining points
        /// dropping by its story points; the line starts at the committed points and ends today.
        /// </summary>
        [Fact]
        public void Measure_HasAPointPerCompletedItem()
        {
            // arrange
            var now = Start.AddDays(3).AddHours(12);
            var completions = new[]
            {
                new Completion("DEV-2", "Second", 3, Start.AddDays(2).AddHours(6)),
                new Completion("DEV-1", "First", 5, Start.AddDays(1).AddHours(12)),
                new Completion("DEV-3", "Third", 2, Start.AddDays(2).AddHours(18))
            };

            // act
            var (_, points) = Measure(Start, 10, 3, 20, completions, now);

            // validation
            Assert.Equal([null, "DEV-1", "DEV-2", "DEV-3", null], points.Select(x => x.Key));
            Assert.Equal([20d, 15, 12, 10, 10], points.Select(x => x.Remaining));
            Assert.Equal([0d, 1.5, 2.25, 2.75, 3.5], points.Select(x => x.Day));
            Assert.True(points[^1].Now);
        }

        /// <summary>
        /// The daily values are the remaining points at the start of each day, today's value
        /// last; they are measured, not a straight line to today.
        /// </summary>
        [Fact]
        public void Measure_ReadsTheDailyValuesOffTheCompletions()
        {
            // arrange
            var now = Start.AddDays(4).AddHours(1);
            var completions = new[]
            {
                new Completion("DEV-1", "First", 8, Start.AddDays(1).AddHours(12)),
                new Completion("DEV-2", "Second", 4, Start.AddDays(3).AddHours(23))
            };

            // act
            var (actual, _) = Measure(Start, 10, 4, 20, completions, now);

            // validation
            Assert.Equal([20d, 20, 12, 12, 8], actual);
        }

        /// <summary>
        /// An item done before the sprint started counts at its start; nothing done keeps the
        /// line level at the committed points.
        /// </summary>
        [Fact]
        public void Measure_ClampsToTheSprint()
        {
            // arrange
            var now = Start.AddDays(2);

            // act
            var (early, earlyPoints) = Measure(Start, 10, 2, 10, [new Completion("DEV-1", "Early", 4, Start.AddDays(-3))], now);
            var (none, nonePoints) = Measure(Start, 10, 2, 10, [], now);

            // validation
            Assert.Equal(0, earlyPoints[1].Day);
            Assert.Equal([6d, 6, 6], early);
            Assert.Equal([10d, 10, 10], none);
            Assert.Equal(2, nonePoints.Count);
        }

        /// <summary>
        /// The overview the framework answered gets the measured line and the points; other
        /// figures stay as they were.
        /// </summary>
        [Fact]
        public void Apply_RewritesTheBurndownOfTheOverview()
        {
            // arrange
            var json = "{\"name\":\"Sprint 2\",\"daysTotal\":14,\"daysElapsed\":2,\"committedPoints\":10,\"completedPoints\":0,"
                + "\"burndown\":{\"ideal\":[10,5,0],\"actual\":[10,10,10]}}";
            var response = new ResponseOK { Content = Encoding.UTF8.GetBytes(json) };
            var sprint = new Model.Entities.Sprint { Start = Start, State = Model.Entities.SprintState.Active };

            // act
            var result = Apply(response, sprint, [], _ => false, Start.AddDays(2));

            // validation
            var overview = JsonNode.Parse((byte[])((Response)result).Content)!.AsObject();
            Assert.Equal("Sprint 2", overview["name"]!.GetValue<string>());
            Assert.Equal(3, overview["burndown"]!["actual"]!.AsArray().Count);
            Assert.Equal(2, overview["burndown"]!["points"]!.AsArray().Count);
            Assert.True(overview["burndown"]!["points"]![1]!["now"]!.GetValue<bool>());
        }

        /// <summary>
        /// An answer without an active sprint is left as it is.
        /// </summary>
        [Fact]
        public void Apply_LeavesNoSprintAlone()
        {
            // arrange
            var response = new ResponseOK { Content = Encoding.UTF8.GetBytes("null") };

            // act
            var result = Apply(response, new Model.Entities.Sprint { Start = Start }, [], _ => false, Start);

            // validation
            Assert.Equal("null", Encoding.UTF8.GetString((byte[])((Response)result).Content));
        }
    }
}
