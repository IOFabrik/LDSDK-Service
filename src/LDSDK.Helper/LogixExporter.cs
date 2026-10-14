// SDK open/save-as pattern adapted from Rockwell's MIT-licensed custom tools.
// Copyright (c) 2025 Rockwell Automation. See notices/custom-tools-LICENSE.txt.
using LDSDK.Core;
using RockwellAutomation.LogixDesigner;
using RockwellAutomation.LogixDesigner.Logging;

namespace LDSDK.Helper;

internal sealed class LogixExporter : ILogixExporter
{
    public async Task ExportAsync(string copiedAcd, string exportedL5x, Action settled)
    {
        // Open failure leaves cleanup uncertain: no unverified idle API or
        // process-killing workaround is used to release the interruption guard.
        var project = await LogixProject.OpenLogixProjectAsync(copiedAcd, new StdOutEventLogger());
        try
        {
            await project.SaveAsAsync(exportedL5x, false);
        }
        finally
        {
            project.Dispose();
            settled();
        }
    }
}
