FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY RentCar.Api/global.json ./global.json
COPY RentCar.Api/RentCar.Api.slnx RentCar.Api/
COPY RentCar.Api/RentCar.Api.csproj RentCar.Api/
COPY RentCar.Tests/RentCar.Tests.csproj RentCar.Tests/
COPY .config/dotnet-tools.json .config/
RUN dotnet restore RentCar.Api/RentCar.Api.slnx
COPY RentCar.Api/ RentCar.Api/
COPY RentCar.Tests/ RentCar.Tests/
RUN dotnet build RentCar.Api/RentCar.Api.slnx -c Release --no-restore

FROM build AS tests
ENV ASPNETCORE_ENVIRONMENT=Testing
ENTRYPOINT ["dotnet", "test", "RentCar.Api/RentCar.Api.slnx", "-c", "Release", "--no-build", "--no-restore", "--logger", "console;verbosity=detailed"]

FROM build AS publish
RUN dotnet publish RentCar.Api/RentCar.Api.csproj -c Release --no-build --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
COPY --from=publish /app/publish .
RUN mkdir -p /app/data && chown app:app /app/data
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "RentCar.Api.dll"]
