using System.Threading.Tasks;
using Reqnroll;
using Reqnroll.Plugins;
using Reqnroll.UnitTestProvider;

[assembly: global::Reqnroll.Plugins.RuntimePlugin(typeof(Catchy.ReqnrollPlugin.CatchyPlugin))]

namespace Catchy.ReqnrollPlugin
{
    /// <summary>
    /// Runtime side of the plugin: a <see cref="StatefulAsserter"/> per scenario (in the scenario container and as
    /// the ambient asserter) and the binding for the generated flush step.
    /// </summary>
    public sealed class CatchyPlugin : IRuntimePlugin
    {
        public void Initialize(RuntimePluginEvents events, RuntimePluginParameters parameters,
            UnitTestProviderConfiguration config)
        {
            // Lets Reqnroll find the generated flush step (SoftFlushStep) without the user listing this assembly.
            events.ConfigurationDefaults += (_, args) =>
            {
                var assemblyName = typeof(CatchyPlugin).Assembly.GetName().Name;
                if (!args.ReqnrollConfiguration.AdditionalStepAssemblies.Contains(assemblyName))
                    args.ReqnrollConfiguration.AdditionalStepAssemblies.Add(assemblyName);
            };

            events.CustomizeGlobalDependencies += (_, _) => ReqnrollAmbientProvider.EnsureRegistered();

            events.CustomizeScenarioDependencies += (_, args) =>
            {
                var output = args.ObjectContainer.Resolve<IReqnrollOutputHelper>();
                var statefulAsserter = Asserter.NewStateful(s => s.OnSoftFailure = [.. s.OnSoftFailure, (info =>
                {
                    output.WriteLine($"[SOFT FAIL]: {info.Exception?.Message ?? info.ToString()}");
                    return default;
                })]);
                args.ObjectContainer.RegisterInstanceAs(statefulAsserter);
                ReqnrollAmbientProvider.SetStateful(statefulAsserter);
            };
        }
    }
}
