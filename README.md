# API Performance Testing

This project will deploy an Azure Container Environment and two container apps. The solution, shows a proxyapi application which calls a the realapi which is expected to take a few minutes to complete. To avoid the timeouts with the gateway, the proxy is configured with a 5 minute idle timeout and targets the realapi's internal endpoint. We're using the IHttpClientFactory to maximize socket reuse, and provide the configuratiom for the connection.

```csharp
        builder.Services.AddHttpClient("realApiClient", client =>
        {
            client.Timeout = TimeSpan.FromMinutes(4);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        });
```

## Prerequisites

- [Azure Developer CLI (azd)](https://learn.microsoft.com/azure/developer/azure-developer-cli/install-azd)
- Azure subscription

## Getting Started

### Provision the Environment

To provision all Azure resources required for this project:

```bash
azd up
```

This command will:
- Prompt you to select an Azure subscription
- Prompt you to select an Azure region
- Provision all required Azure resources
- Deploy the application

### Running the app

Once you've deployed the resource for your environment, you'll find the .azure/_environment_/.env file contains a PROXY_API_FQDN entry - set the environment variable to this value before running the clientapp

```pwsh
$env:PROXY_API_FQDN=proxyapi.xxxxxxx.xxxx..azurecontainerapps.io
dotnet run --project .\src\clientapp\clientapp.csproj
```

### Deprovision the Environment

To remove all Azure resources and clean up:

```bash
azd down
```

This command will delete all resources provisioned by `azd up`.

## Project Structure

```
.
├── README.md
├── azure.yaml
└── infra/
```

## Learn More

- [Azure Developer CLI Documentation](https://learn.microsoft.com/azure/developer/azure-developer-cli/)