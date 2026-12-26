using Watchious.Samples.AssistantServer;

// ⚠️ With a real model, the server also has to check who asks: AddAuthentication, and RequireAuthorization on the endpoint.
await Assistant.Create("http://localhost:5294", new ScriptedModel()).RunAsync();
