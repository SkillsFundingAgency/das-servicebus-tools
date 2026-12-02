using SFA.DAS.Payments.External.Messages.Events.HiringGrant;
using SFA.DAS.ServiceBus.Tools.Functions.Services;

namespace SFA.DAS.ServiceBus.Tools.Functions.Functions;

public class InstalmentEmploymentVerificationCompletedFunction(IMessageProcessor messageProcessor)
{
    [Function("InstalmentEmploymentVerificationCompleted")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "InstalmentEmploymentVerificationCompleted")] HttpRequestData req,
        FunctionContext functionContext)
    {
        try
        {
            await messageProcessor.PublishEvent<InstalmentEmploymentVerificationCompleted>(req.Body, functionContext);
        }
        catch
        {
            return req.CreateResponse(HttpStatusCode.BadRequest);
        }

        return req.CreateResponse(HttpStatusCode.OK);
    }
}
