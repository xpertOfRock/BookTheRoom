FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["PartnerChannel/PartnerChannel.csproj", "PartnerChannel/"]
COPY ["Shared.Messaging/Shared.Messaging.csproj", "Shared.Messaging/"]
COPY ["Shared.Messaging.RabbitMq/Shared.Messaging.RabbitMq.csproj", "Shared.Messaging.RabbitMq/"]
RUN dotnet restore "PartnerChannel/PartnerChannel.csproj"
COPY PartnerChannel/ PartnerChannel/
COPY Shared.Messaging/ Shared.Messaging/
COPY Shared.Messaging.RabbitMq/ Shared.Messaging.RabbitMq/
RUN dotnet publish "PartnerChannel/PartnerChannel.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
USER app
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "PartnerChannel.dll"]
