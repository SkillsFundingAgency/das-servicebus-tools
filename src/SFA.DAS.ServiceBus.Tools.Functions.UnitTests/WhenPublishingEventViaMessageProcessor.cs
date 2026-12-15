using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Moq;
using NServiceBus;
using NUnit.Framework;
using SFA.DAS.EmployerAccounts.Messages.Events;
using SFA.DAS.EmployerFinance.Messages.Events;
using SFA.DAS.Learning.Types;
using SFA.DAS.Payments.External.Messages.Events.HiringGrant;
using SFA.DAS.ServiceBus.Tools.Functions.Extensions;
using SFA.DAS.ServiceBus.Tools.Functions.Functions;
using SFA.DAS.ServiceBus.Tools.Functions.Services;

namespace SFA.DAS.ServiceBus.Tools.Functions.UnitTests;

public class WhenPublishingEventViaMessageProcessor
{
    [Test]
    public async Task Then_Endpoint_Publish_Is_Called()
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        var logger = new Mock<ILogger<MessageProcessor>>();
        var sut = new MessageProcessor(endpoint.Object, logger.Object);
        var context = Mock.Of<FunctionContext>();
        var payload = "{\"AccountId\":123,\"ApprenticeshipEmployerType\":1}";
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        await sut.PublishEvent<ApprenticeshipEmployerTypeChangeEvent>(stream, context);

        endpoint.Verify(
            x => x.Publish(
                It.Is<ApprenticeshipEmployerTypeChangeEvent>(e => e.AccountId == 123),
                context),
            Times.Once);
    }

    [Test]
    public void Then_Exception_Is_Thrown_When_Publish_Fails()
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        endpoint
            .Setup(x => x.Publish(It.IsAny<ApprenticeshipEmployerTypeChangeEvent>(), It.IsAny<FunctionContext>()))
            .ThrowsAsync(new Exception("publish failed"));
        var logger = new Mock<ILogger<MessageProcessor>>();
        var sut = new MessageProcessor(endpoint.Object, logger.Object);
        var context = Mock.Of<FunctionContext>();
        var payload = "{\"AccountId\":123,\"ApprenticeshipEmployerType\":1}";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        Assert.ThrowsAsync<Exception>(() => sut.PublishEvent<ApprenticeshipEmployerTypeChangeEvent>(stream, context));
    }

    [Test]
    public async Task WhenPublishingRefreshEmployerLevyDataCompletedEvent_Then_Endpoint_Publish_Is_Called()
    {
        // Arrange
        var endpoint = new Mock<IFunctionEndpoint>();
        var logger = new Mock<ILogger<MessageProcessor>>();
        var sut = new MessageProcessor(endpoint.Object, logger.Object);
        var context = Mock.Of<FunctionContext>();
        var payload = "{\"AccountId\":1001,\"PayeRef\":\"123/AB45678\",\"LastLevyDeclarationDate\":\"2024-03-15T00:00:00\",\"PeriodMonth\":6,\"PeriodYear\":\"2526\",\"LevyImported\":false,\"LevyTransactionValue\":0,\"Created\":\"2026-06-20T10:00:00Z\"}";
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        // Act
        await sut.PublishEvent<RefreshEmployerLevyDataCompletedEvent>(stream, context);

        // Assert
        endpoint.Verify(
            x => x.Publish(
                It.Is<RefreshEmployerLevyDataCompletedEvent>(e =>
                    e.AccountId == 1001 &&
                    e.PayeRef == "123/AB45678" &&
                    e.LastLevyDeclarationDate == new DateTime(2024, 3, 15) &&
                    e.PeriodMonth == 6 &&
                    e.PeriodYear == "2526" &&
                    !e.LevyImported &&
                    e.LevyTransactionValue == 0 &&
                    e.Created == new DateTime(2026, 6, 20, 10, 0, 0, DateTimeKind.Utc)),
                context),
            Times.Once);
    }

    [Test]
    public void WhenPublishingRefreshEmployerLevyDataCompletedEvent_And_Publish_Fails_Then_Exception_Is_Thrown()
    {
        // Arrange
        var endpoint = new Mock<IFunctionEndpoint>();
        endpoint
            .Setup(x => x.Publish(It.IsAny<RefreshEmployerLevyDataCompletedEvent>(), It.IsAny<FunctionContext>()))
            .ThrowsAsync(new Exception("publish failed"));
        var logger = new Mock<ILogger<MessageProcessor>>();
        var sut = new MessageProcessor(endpoint.Object, logger.Object);
        var context = Mock.Of<FunctionContext>();
        var payload = "{\"AccountId\":1001,\"Created\":\"2026-06-20T10:00:00Z\"}";
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        // Act // Assert
        Assert.ThrowsAsync<Exception>(() => sut.PublishEvent<RefreshEmployerLevyDataCompletedEvent>(stream, context));
    }

    [Test]
    public async Task WhenPublishingApprovedLearningUpdatedEvent_Then_PriceScheduleIsPublished()
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        var logger = new Mock<ILogger<MessageProcessor>>();
        var sut = new MessageProcessor(endpoint.Object, logger.Object);
        var context = Mock.Of<FunctionContext>();
        var payload = """
                      {
                        "apprenticeshipId": 126625,
                        "learningKey": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
                        "learningType": "apprenticeship",
                        "changes": [],
                        "prices": [
                          {
                            "trainingPrice": 14000,
                            "assessmentPrice": 1000,
                            "effectiveFrom": "2026-10-02"
                          },
                          {
                            "trainingPrice": 15000,
                            "assessmentPrice": 1000,
                            "effectiveFrom": "2027-04-01"
                          }
                        ]
                      }
                      """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        await sut.PublishEvent<ApprovedLearningUpdatedEvent>(stream, context);

        endpoint.Verify(
            x => x.Publish(
                It.Is<ApprovedLearningUpdatedEvent>(e =>
                    e.ApprenticeshipId == 126625 &&
                    e.Prices.Count == 2 &&
                    e.Prices[0].TrainingPrice == 14000 &&
                    e.Prices[0].AssessmentPrice == 1000 &&
                    e.Prices[0].EffectiveFrom == new DateTime(2026, 10, 2) &&
                    e.Prices[1].TrainingPrice == 15000 &&
                    e.Prices[1].AssessmentPrice == 1000 &&
                    e.Prices[1].EffectiveFrom == new DateTime(2027, 4, 1)),
                context),
            Times.Once);
    }

    [Test]
    public async Task WhenPublishingRequestingPreEmploymentVerification_Then_EventFieldsArePublishedAndResponseIsOk()
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        var processor = new MessageProcessor(endpoint.Object, Mock.Of<ILogger<MessageProcessor>>());
        var function = new RequestingPreEmploymentVerificationFunction(processor);
        var context = Mock.Of<FunctionContext>();
        var eventId = Guid.Parse("01a1e929-92c9-7a3f-8b21-4c6d9e0f1a01");
        var requestTime = new DateTime(2026, 11, 17, 10, 15, 0, DateTimeKind.Utc);
        var payload = """
                      {
                        "EventId": "01a1e929-92c9-7a3f-8b21-4c6d9e0f1a01",
                        "UKPRN": 10012345,
                        "ULN": 3234567890,
                        "EmployerAccountIdentifier": 322131,
                        "ApprenticeshipId": 2321,
                        "RequestTime": "2026-11-17T10:15:00Z"
                      }
                      """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        endpoint.Verify(
            x => x.Publish(
                It.Is<RequestingPreEmploymentVerification>(e =>
                    e.EventId == eventId &&
                    e.UKPRN == 10012345 &&
                    e.ULN == 3234567890 &&
                    e.EmployerAccountIdentifier == 322131 &&
                    e.ApprenticeshipId == 2321 &&
                    e.RequestTime == requestTime),
                context),
            Times.Once);
    }

    [Test]
    public async Task WhenPublishingRequestingPreEmploymentVerificationFails_Then_ResponseIsBadRequest()
    {
        var context = Mock.Of<FunctionContext>();
        await using var stream = new MemoryStream();
        var processor = new Mock<IMessageProcessor>();
        processor.Setup(p => p.PublishEvent<RequestingPreEmploymentVerification>(stream, context))
            .ThrowsAsync(new InvalidOperationException("publish failed"));
        var function = new RequestingPreEmploymentVerificationFunction(processor.Object);

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        processor.Verify(p => p.PublishEvent<RequestingPreEmploymentVerification>(stream, context), Times.Once);
    }

    [Test]
    public async Task WhenPublishingRequestingInstalmentEmploymentVerification_Then_EventFieldsArePublishedAndResponseIsOk()
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        var processor = new MessageProcessor(endpoint.Object, Mock.Of<ILogger<MessageProcessor>>());
        var function = new RequestingInstalmentEmploymentVerificationFunction(processor);
        var context = Mock.Of<FunctionContext>();
        var eventId = Guid.Parse("01a5c3d0-0a12-7b56-8c47-7a9b1c2d3e04");
        var requestTime = new DateTime(2027, 8, 1, 9, 0, 0, DateTimeKind.Utc);
        var payload = """
                      {
                        "EventId": "01a5c3d0-0a12-7b56-8c47-7a9b1c2d3e04",
                        "UKPRN": 10012345,
                        "ULN": 1234567890,
                        "EmployerAccountIdentifier": 322131,
                        "ApprenticeshipId": 2321,
                        "InstalmentNumber": 2,
                        "RequestTime": "2027-08-01T09:00:00Z"
                      }
                      """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        endpoint.Verify(
            x => x.Publish(
                It.Is<RequestingInstalmentEmploymentVerification>(e =>
                    e.EventId == eventId &&
                    e.UKPRN == 10012345 &&
                    e.ULN == 1234567890 &&
                    e.EmployerAccountIdentifier == 322131 &&
                    e.ApprenticeshipId == 2321 &&
                    e.InstalmentNumber == 2 &&
                    e.RequestTime == requestTime),
                context),
            Times.Once);
    }

    [Test]
    public async Task WhenPublishingRequestingInstalmentEmploymentVerificationFails_Then_ResponseIsBadRequest()
    {
        var context = Mock.Of<FunctionContext>();
        await using var stream = new MemoryStream();
        var processor = new Mock<IMessageProcessor>();
        processor.Setup(p => p.PublishEvent<RequestingInstalmentEmploymentVerification>(stream, context))
            .ThrowsAsync(new InvalidOperationException("publish failed"));
        var function = new RequestingInstalmentEmploymentVerificationFunction(processor.Object);

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        processor.Verify(p => p.PublishEvent<RequestingInstalmentEmploymentVerification>(stream, context), Times.Once);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task WhenPublishingPreEmploymentVerificationCompleted_Then_EventFieldsArePublishedAndResponseIsOk(bool notEmployed)
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        var processor = new MessageProcessor(endpoint.Object, Mock.Of<ILogger<MessageProcessor>>());
        var function = new PreEmploymentVerificationCompletedFunction(processor);
        var context = Mock.Of<FunctionContext>();
        var eventId = Guid.Parse("01a1e92b-1f40-7c12-9d33-5e7f0a1b2c02");
        var completionTime = new DateTime(2026, 11, 17, 10, 42, 18, DateTimeKind.Utc);
        var payload = $$"""
                      {
                        "EventId": "01a1e92b-1f40-7c12-9d33-5e7f0a1b2c02",
                        "UKPRN": 10012345,
                        "ULN": 3234567890,
                        "EmployerAccountIdentifier": 322131,
                        "ApprenticeshipId": 2321,
                        "NotEmployed": {{(notEmployed ? "true" : "false")}},
                        "CompletionTime": "2026-11-17T10:42:18Z"
                      }
                      """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        endpoint.Verify(
            x => x.Publish(
                It.Is<PreEmploymentVerificationCompleted>(e =>
                    e.EventId == eventId &&
                    e.UKPRN == 10012345 &&
                    e.ULN == 3234567890 &&
                    e.EmployerAccountIdentifier == 322131 &&
                    e.ApprenticeshipId == 2321 &&
                    e.NotEmployed == notEmployed &&
                    e.CompletionTime == completionTime),
                context),
            Times.Once);
    }

    [Test]
    public async Task WhenPublishingPreEmploymentVerificationCompletedFails_Then_ResponseIsBadRequest()
    {
        var context = Mock.Of<FunctionContext>();
        await using var stream = new MemoryStream();
        var processor = new Mock<IMessageProcessor>();
        processor.Setup(p => p.PublishEvent<PreEmploymentVerificationCompleted>(stream, context))
            .ThrowsAsync(new InvalidOperationException("publish failed"));
        var function = new PreEmploymentVerificationCompletedFunction(processor.Object);

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        processor.Verify(p => p.PublishEvent<PreEmploymentVerificationCompleted>(stream, context), Times.Once);
    }

    [TestCase(1, true)]
    [TestCase(2, false)]
    public async Task WhenPublishingInstalmentEmploymentVerificationCompleted_Then_EventFieldsArePublishedAndResponseIsOk(
        int instalmentNumber, bool employed)
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        var processor = new MessageProcessor(endpoint.Object, Mock.Of<ILogger<MessageProcessor>>());
        var function = new InstalmentEmploymentVerificationCompletedFunction(processor);
        var context = Mock.Of<FunctionContext>();
        var eventId = Guid.Parse("01a5c3d2-4b80-7d89-9e58-8bac2d3e4f05");
        var completionTime = new DateTime(2027, 2, 15, 9, 27, 44, DateTimeKind.Utc);
        var payload = $$"""
                      {
                        "EventId": "01a5c3d2-4b80-7d89-9e58-8bac2d3e4f05",
                        "UKPRN": 10012345,
                        "ULN": 3234567890,
                        "EmployerAccountIdentifier": 322131,
                        "ApprenticeshipId": 2321,
                        "Employed": {{(employed ? "true" : "false")}},
                        "InstalmentNumber": {{instalmentNumber}},
                        "CompletionTime": "2027-02-15T09:27:44Z"
                      }
                      """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        endpoint.Verify(
            x => x.Publish(
                It.Is<InstalmentEmploymentVerificationCompleted>(e =>
                    e.EventId == eventId &&
                    e.UKPRN == 10012345 &&
                    e.ULN == 3234567890 &&
                    e.EmployerAccountIdentifier == 322131 &&
                    e.ApprenticeshipId == 2321 &&
                    e.Employed == employed &&
                    e.InstalmentNumber == instalmentNumber &&
                    e.CompletionTime == completionTime),
                context),
            Times.Once);
    }

    [Test]
    public async Task WhenPublishingInstalmentEmploymentVerificationCompletedFails_Then_ResponseIsBadRequest()
    {
        var context = Mock.Of<FunctionContext>();
        await using var stream = new MemoryStream();
        var processor = new Mock<IMessageProcessor>();
        processor.Setup(p => p.PublishEvent<InstalmentEmploymentVerificationCompleted>(stream, context))
            .ThrowsAsync(new InvalidOperationException("publish failed"));
        var function = new InstalmentEmploymentVerificationCompletedFunction(processor.Object);

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        processor.Verify(p => p.PublishEvent<InstalmentEmploymentVerificationCompleted>(stream, context), Times.Once);
    }

    [Test]
    public async Task WhenPublishingPreEmploymentVerificationFailed_Then_EventFieldsArePublishedAndResponseIsOk()
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        var processor = new MessageProcessor(endpoint.Object, Mock.Of<ILogger<MessageProcessor>>());
        var function = new PreEmploymentVerificationFailedFunction(processor);
        var context = Mock.Of<FunctionContext>();
        var eventId = Guid.Parse("01a1e92b-2a10-7e45-a1b2-6f8091a2b3c3");
        var correlationId = Guid.Parse("3f2b8c1e-6d4a-4e9b-8a7c-1d2e3f4a5b6c");
        var payload = """
                      {
                        "EventId": "01a1e92b-2a10-7e45-a1b2-6f8091a2b3c3",
                        "UKPRN": 10012345,
                        "ULN": 1234567890,
                        "EmployerAccountIdentifier": 322131,
                        "ApprenticeshipId": 2321,
                        "FailureId": 1,
                        "EVSCorrelationId": "3f2b8c1e-6d4a-4e9b-8a7c-1d2e3f4a5b6c"
                      }
                      """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        endpoint.Verify(
            x => x.Publish(
                It.Is<PreEmploymentVerificationFailed>(e =>
                    e.EventId == eventId &&
                    e.UKPRN == 10012345 &&
                    e.ULN == 1234567890 &&
                    e.EmployerAccountIdentifier == 322131 &&
                    e.ApprenticeshipId == 2321 &&
                    e.FailureId == 1 &&
                    e.EVSCorrelationId == correlationId),
                context),
            Times.Once);
    }

    [Test]
    public async Task WhenPublishingPreEmploymentVerificationFailedFails_Then_ResponseIsBadRequest()
    {
        var context = Mock.Of<FunctionContext>();
        await using var stream = new MemoryStream();
        var processor = new Mock<IMessageProcessor>();
        processor.Setup(p => p.PublishEvent<PreEmploymentVerificationFailed>(stream, context))
            .ThrowsAsync(new InvalidOperationException("publish failed"));
        var function = new PreEmploymentVerificationFailedFunction(processor.Object);

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        processor.Verify(p => p.PublishEvent<PreEmploymentVerificationFailed>(stream, context), Times.Once);
    }

    [Test]
    public async Task WhenPublishingInstalmentEmploymentVerificationFailed_Then_EventFieldsArePublishedAndResponseIsOk()
    {
        var endpoint = new Mock<IFunctionEndpoint>();
        var processor = new MessageProcessor(endpoint.Object, Mock.Of<ILogger<MessageProcessor>>());
        var function = new InstalmentEmploymentVerificationFailedFunction(processor);
        var context = Mock.Of<FunctionContext>();
        var eventId = Guid.Parse("01a5c3d2-5c90-7f01-a069-9cbd3e4f5a06");
        var correlationId = Guid.Parse("7c9d1e2f-3a4b-4c5d-9e6f-0a1b2c3d4e5f");
        var failureTime = new DateTime(2027, 2, 15, 9, 27, 44, DateTimeKind.Utc);
        var payload = """
                      {
                        "EventId": "01a5c3d2-5c90-7f01-a069-9cbd3e4f5a06",
                        "UKPRN": 10012345,
                        "ULN": 1234567890,
                        "EmployerAccountIdentifier": 322131,
                        "ApprenticeshipId": 2321,
                        "FailureId": 1,
                        "FailureTime": "2027-02-15T09:27:44Z",
                        "EVSCorrelationId": "7c9d1e2f-3a4b-4c5d-9e6f-0a1b2c3d4e5f",
                        "InstalmentNumber": 2
                      }
                      """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        endpoint.Verify(
            x => x.Publish(
                It.Is<InstalmentEmploymentVerificationFailed>(e =>
                    e.EventId == eventId &&
                    e.UKPRN == 10012345 &&
                    e.ULN == 1234567890 &&
                    e.EmployerAccountIdentifier == 322131 &&
                    e.ApprenticeshipId == 2321 &&
                    e.FailureId == 1 &&
                    e.FailureTime == failureTime &&
                    e.EVSCorrelationId == correlationId &&
                    e.InstalmentNumber == 2),
                context),
            Times.Once);
    }

    [Test]
    public async Task WhenPublishingInstalmentEmploymentVerificationFailedFails_Then_ResponseIsBadRequest()
    {
        var context = Mock.Of<FunctionContext>();
        await using var stream = new MemoryStream();
        var processor = new Mock<IMessageProcessor>();
        processor.Setup(p => p.PublishEvent<InstalmentEmploymentVerificationFailed>(stream, context))
            .ThrowsAsync(new InvalidOperationException("publish failed"));
        var function = new InstalmentEmploymentVerificationFailedFunction(processor.Object);

        var result = await function.Run(CreateRequest(context, stream), context);

        Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        processor.Verify(p => p.PublishEvent<InstalmentEmploymentVerificationFailed>(stream, context), Times.Once);
    }

    [TestCase(typeof(PreEmploymentVerificationCompleted), true)]
    [TestCase(typeof(InstalmentEmploymentVerificationCompleted), true)]
    [TestCase(typeof(RequestingPreEmploymentVerification), true)]
    [TestCase(typeof(RequestingInstalmentEmploymentVerification), true)]
    [TestCase(typeof(PreEmploymentVerificationFailed), true)]
    [TestCase(typeof(InstalmentEmploymentVerificationFailed), true)]
    [TestCase(typeof(ApprovedLearningUpdatedEvent), true)]
    [TestCase(typeof(object), false)]
    public void WhenConfiguringMessageConventions_Then_EventsAreRecognised(Type messageType, bool expected)
    {
        var conventions = new EndpointConfiguration("ServiceBusTools.Tests").Conventions();
        NServiceBusExtensions.ConfigureMessageConventions(conventions);

        Assert.That(conventions.Conventions.IsEventType(messageType), Is.EqualTo(expected));
    }

    private static HttpRequestData CreateRequest(FunctionContext context, Stream body)
    {
        var response = new Mock<HttpResponseData>(context);
        response.SetupProperty(r => r.StatusCode);
        var request = new Mock<HttpRequestData>(context);
        request.SetupGet(r => r.Body).Returns(body);
        request.Setup(r => r.CreateResponse()).Returns(response.Object);
        return request.Object;
    }
}
