using System;

namespace ProtocolStudio.VS
{
    internal static class PackageGuids
    {
        public const string PackageGuidString = "4b27bb39-e0fb-40d5-9888-eaa52ae50d0d";
        public const string CommandSetGuidString = "d15000f7-d8c8-4c45-9005-34f3fd8a3136";
        public const string ToolWindowGuidString = "e9c46898-0f10-4b8b-ba43-250c5607ad8c";

        public static readonly Guid CommandSet = new Guid(CommandSetGuidString);
    }

    internal static class PackageIds
    {
        public const int OpenToolWindowCommandId = 0x0100;
        public const int GenerateActiveDocumentCommandId = 0x0101;
    }
}
