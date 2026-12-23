using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using VL.Core.Import;
using VL.Lib.Collections;
using Xunit;

namespace VL.NetTopologySuite.GeoJSON.Tests;

// The shape of every node: the vvvv-node-design skill, sections 4 and 6. Carried from
// VL.NetTopologySuite 2026-12-23, when Success and Error Message replaced this package's own pins.
public class NodeShapeTests
{
    static string PinName(ParameterInfo p) => p.GetCustomAttribute<PinAttribute>()?.Name ?? p.Name!;

    // VL splits a camelCase identifier into words; a [Pin(Name)] is taken as written.
    static string Label(ParameterInfo p) =>
        string.Concat(PinName(p).Select((ch, i) => i > 0 && char.IsUpper(ch) && char.IsLower(PinName(p)[i - 1]) ? " " + ch : ch.ToString()))
            .Replace(" ", "").ToLowerInvariant();

    static IEnumerable<string> Problems()
    {
        foreach (var node in NodeScan.Nodes())
        {
            var inputs = node.Inputs.Select(Label).ToList();
            var outputs = node.Outputs.Select(Label).ToList();
            // The returned value is an output pin too, named by [return: Pin].
            var returned = node.Method.ReturnParameter;
            if (returned.ParameterType != typeof(void))
            {
                var pinName = returned.GetCustomAttribute<PinAttribute>()?.Name;
                if (pinName is not null)
                    outputs.Insert(0, pinName.Replace(" ", "").ToLowerInvariant());
            }

            int enabled = inputs.IndexOf("enabled");
            if (enabled >= 0 && enabled != inputs.Count - 1)
                yield return $"{node}: Enabled is input {enabled + 1} of {inputs.Count}, not the last";

            int trigger = inputs.IndexOf("trigger");
            if (trigger >= 0 && trigger != (enabled >= 0 ? inputs.Count - 2 : inputs.Count - 1))
                yield return $"{node}: Trigger is not the last input (before Enabled)";

            // A failure is Success then Error Message, the last two outputs (section 6).
            int success = outputs.IndexOf("success"), error = outputs.IndexOf("errormessage");
            if (error >= 0 && success < 0)
                yield return $"{node}: Error Message without Success";
            if (error >= 0 && (success != outputs.Count - 2 || error != outputs.Count - 1))
                yield return $"{node}: Success and Error Message are not the last two outputs";
            if (success >= 0 && error < 0)
                yield return $"{node}: Success without Error Message - a reader says why it failed";
            if (outputs.Contains("status"))
                yield return $"{node}: a Status output - it is Success and Error Message";

            // Never an input and an output of one name: the editor wires the wrong one.
            foreach (var same in inputs.Intersect(outputs))
                yield return $"{node}: an input and an output both called {same}";

            // An output list is VL's Spread, not a .NET interface the IOBox prints as a type name.
            foreach (var t in node.Outputs.Select(p => p.ParameterType.GetElementType()!).Append(node.Method.ReturnType))
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
                    yield return $"{node}: outputs {t.Name}; a list output is a Spread";
        }
    }

    [Fact]
    public void Every_node_has_the_family_shape()
    {
        var problems = Problems().ToList();
        Assert.True(problems.Count == 0, $"{problems.Count} shape problem(s):\n  " + string.Join("\n  ", problems));
    }

    [Fact]
    public void The_scan_sees_every_node()
        // A scan that silently found fewer would pass anything.
        => Assert.Equal(3, NodeScan.Nodes().Count());
}
