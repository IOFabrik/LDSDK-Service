// SDK open/save-as pattern adapted from Rockwell's MIT-licensed custom tools.
// Copyright (c) 2025 Rockwell Automation. See notices/custom-tools-LICENSE.txt.
using LDSDK.Core;
using RockwellAutomation.LogixDesigner;
using RockwellAutomation.LogixDesigner.Logging;

namespace LDSDK.Helper;

internal sealed class LogixConverter : ILogixConverter
{
    public async Task ConvertAsync(string source, string destination, Action settled)
    {
        var project = await LogixProject.OpenLogixProjectAsync(source, new StdOutEventLogger());
        try
        {
            await project.SaveAsAsync(destination, false);
        }
        finally
        {
            project.Dispose();
            settled();
        }
    }
}
