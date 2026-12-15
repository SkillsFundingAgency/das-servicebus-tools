using Microsoft.Extensions.Hosting;
using NServiceBus;
using SFA.DAS.Payments.External.Messages.Events.HiringGrant;

namespace SFA.DAS.ServiceBus.Tools.Functions.Extensions;

public static class NServiceBusExtensions
{
    private const string EndpointName = "SFA.DAS.ServiceBus.Tools.Functions";
    private const string ErrorEndpointName = $"{EndpointName}-error";

    public static IHostBuilder ConfigureNServiceBus(this IHostBuilder hostBuilder)
    {
        hostBuilder.UseNServiceBus(EndpointName, (config, endpointConfiguration) =>
        {
            endpointConfiguration.Routing.AddRouting();
            endpointConfiguration.AdvancedConfiguration.AssemblyScanner().ScanFileSystemAssemblies = false;
            endpointConfiguration.AdvancedConfiguration.SendFailedMessagesTo(ErrorEndpointName);
            ConfigureMessageConventions(endpointConfiguration.AdvancedConfiguration.Conventions());

            if (!string.IsNullOrEmpty(config["NServiceBusLicense"]))
            {
                var decodedLicence = WebUtility.HtmlDecode(config["NServiceBusLicense"]);
                endpointConfiguration.AdvancedConfiguration.License(decodedLicence);
            }

#if DEBUG
            var transport = endpointConfiguration.AdvancedConfiguration.UseTransport<LearningTransport>();
            transport.StorageDirectory(Path.Combine(Directory.GetCurrentDirectory().Substring(0, Directory.GetCurrentDirectory().IndexOf("src")), @"src\.learningtransport"));
#endif
        });

        return hostBuilder;
    }

    internal static void ConfigureMessageConventions(ConventionsBuilder conventions)
    {
        conventions
            .DefiningCommandsAs(IsCommand)
            .DefiningEventsAs(t =>
                t == typeof(RequestingPreEmploymentVerification) ||
                t == typeof(RequestingInstalmentEmploymentVerification) ||
                t == typeof(PreEmploymentVerificationCompleted) ||
                t == typeof(InstalmentEmploymentVerificationCompleted) ||
                t == typeof(PreEmploymentVerificationFailed) ||
                t == typeof(InstalmentEmploymentVerificationFailed) ||
                t.Name.EndsWith("Event"));
    }

    private static bool IsCommand(Type t) => t is ICommand || IsDasMessage(t, "Messages.Commands");

    private static bool IsDasMessage(Type t, string namespaceSuffix)
        => t.Namespace != null &&
           t.Namespace.StartsWith("SFA.DAS") &&
           t.Namespace.EndsWith(namespaceSuffix);
}
