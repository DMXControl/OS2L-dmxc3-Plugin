using LumosLIB.Kernel.Plugin;
using LumosLIB.Tools;
using LumosProtobuf.Input;
using org.dmxc.lumos.Kernel.Input.v2;
using org.dmxc.lumos.Kernel.Input.v2.PluginNodes;
using Os2lPlugin.MessageFormats;
using System;
using System.Threading;

namespace Os2lPlugin
{
    /// <summary>
    /// The node type "OS2L Beat" with the values of the beat messages, which the DJ software sends.
    /// Its element is only offered while a DJ software is connected, so the nodes show that the values are missing.
    /// </summary>
    public sealed class Os2lBeatNodeType : IDisposable
    {
        public const string TYPE_ID = "Beat";
        public const string ELEMENT_ID = "OS2L";
        public const string BEAT_PORT_ID = "Beat";
        public const string CHANGE_PORT_ID = "Change";
        public const string POSITION_PORT_ID = "Position";
        public const string BPM_PORT_ID = "Bpm";
        public const string STRENGTH_PORT_ID = "Strength";

        private const string CATEGORY = "OS2L";

        // The IDs of the input sources of older projects
        private const string LEGACY_BEAT_ID = "{dc94cd84-66ac-474c-8e06-1202a604692a}";
        private const string LEGACY_CHANGE_ID = "{02d0c640-ddd0-4bea-8339-dea8e0f6c8da}";
        private const string LEGACY_POSITION_ID = "{86c29be1-f12d-4965-a947-d8d47423bb3a}";
        private const string LEGACY_BPM_ID = "{ee42a4d5-8360-47f3-94e5-5197e2d5b1e9}";
        private const string LEGACY_STRENGTH_ID = "{9e364d13-42fc-4ec9-ba9e-1ea9c173ff19}";

        private readonly IPluginNodeType _type;
        private long _beatCount;

        public Os2lBeatNodeType(IPlugin plugin)
        {
            _type = InputManager.getInstance().RegisterPluginNodeType(CreateBuilder(plugin));
        }

        public void Dispose() => _type.Dispose();

        public void SetConnected(bool connected)
        {
            _type.SetElements(connected ? new[] { new PluginNodeElement(ELEMENT_ID, CATEGORY) } : Array.Empty<PluginNodeElement>());
        }

        public void SetBeat(OS2LBeatMessage beatMessage)
        {
            _type.SetOutputValue(ELEMENT_ID, CHANGE_PORT_ID, beatMessage.Change);
            _type.SetOutputValue(ELEMENT_ID, POSITION_PORT_ID, (double)beatMessage.Position);
            _type.SetOutputValue(ELEMENT_ID, BPM_PORT_ID, Math.Max(0.0, beatMessage.Bpm));
            _type.SetOutputValue(ELEMENT_ID, STRENGTH_PORT_ID, beatMessage.Strength.Limit(0.0, 1.0));

            // Last, so the nodes, which react on the beat, have the values of this beat
            var beat = (ulong)Interlocked.Increment(ref _beatCount);
            _type.SetOutputValue(ELEMENT_ID, BEAT_PORT_ID, beat);
        }

        private static PluginNodeTypeBuilder CreateBuilder(IPlugin plugin)
        {
            return PluginNodeTypeBuilder.Create(plugin, TYPE_ID, "OS2L Beat")
                .WithCategory(CATEGORY)
                .WithDescription("The beat of the DJ software, which sends it via OS2L")
                .AddOutput(BEAT_PORT_ID, "Beat", EWellKnownInputType.Beat)
                .AddOutput(CHANGE_PORT_ID, "Change", EWellKnownInputType.Bool)
                .AddOutput(POSITION_PORT_ID, "Position", EWellKnownInputType.Numeric)
                .AddOutput(BPM_PORT_ID, "BPM", EWellKnownInputType.Numeric, 0.0)
                .AddOutput(STRENGTH_PORT_ID, "Strength", EWellKnownInputType.Numeric, 0.0, 1.0)
                .AddLegacyMapping(LEGACY_BEAT_ID, false, ELEMENT_ID, BEAT_PORT_ID)
                .AddLegacyMapping(LEGACY_CHANGE_ID, false, ELEMENT_ID, CHANGE_PORT_ID)
                .AddLegacyMapping(LEGACY_POSITION_ID, false, ELEMENT_ID, POSITION_PORT_ID)
                .AddLegacyMapping(LEGACY_BPM_ID, false, ELEMENT_ID, BPM_PORT_ID)
                .AddLegacyMapping(LEGACY_STRENGTH_ID, false, ELEMENT_ID, STRENGTH_PORT_ID);
        }
    }
}
