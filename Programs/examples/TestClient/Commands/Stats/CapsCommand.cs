using System;
using System.Linq;
using System.Text;
using LibreMetaverse;

namespace TestClient.Commands.Stats
{
    public class CapsCommand : Command
    {
        public CapsCommand(TestClient testClient)
        {
            Name = "caps";
            Description = "Shows the caps rate limiter's per-lane queue depth and recent request counts";
            Category = CommandCategory.Simulator;
        }

        public override string Execute(string[] args, UUID fromAgentID)
        {
            var output = new StringBuilder();
            foreach (var lane in Client.CapsRateLimiter.AllStats().OrderBy(s => s.Lane))
            {
                output.AppendLine(lane.ToString());
            }
            return output.ToString();
        }
    }
}
