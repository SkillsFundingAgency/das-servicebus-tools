using SFA.DAS.Payments.External.Messages.Events.HiringGrant;
using SFA.DAS.ServiceBus.Tools.Functions.Services;

namespace SFA.DAS.ServiceBus.Tools.Functions.Functions;

public class PreEmploymentVerificationFailedFunction(IMessageProcessor messageProcessor)
{
    [Function("PreEmploymentVerificationFailed")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "PreEmploymentVerificationFailed")] HttpRequestData req,
        FunctionContext functionContext)
    {
        try
        {
            await messageProcessor.PublishEvent<PreEmploymentVerificationFailed>(req.Body, functionContext);
        }
        catch
        {
            return req.CreateResponse(HttpStatusCode.BadRequest);
        }

        return req.CreateResponse(HttpStatusCode.OK);
    }
}