FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY PilatesStudio.slnx ./
COPY src/PilatesStudio.Domain/PilatesStudio.Domain.csproj src/PilatesStudio.Domain/
COPY src/PilatesStudio.Application/PilatesStudio.Application.csproj src/PilatesStudio.Application/
COPY src/PilatesStudio.Infrastructure/PilatesStudio.Infrastructure.csproj src/PilatesStudio.Infrastructure/
COPY src/PilatesStudio.Web/PilatesStudio.Web.csproj src/PilatesStudio.Web/

RUN dotnet restore src/PilatesStudio.Web/PilatesStudio.Web.csproj

COPY src/ src/
RUN dotnet publish src/PilatesStudio.Web/PilatesStudio.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV TZ=Asia/Ho_Chi_Minh
ENTRYPOINT ["sh", "-c", "dotnet PilatesStudio.Web.dll --urls http://0.0.0.0:${PORT:-8080}"]

