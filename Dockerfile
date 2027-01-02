# Two stages: the big SDK image builds the app, the small runtime image runs it.
# Build:  docker build -t workorderhub .

# Stage 1: build. This image has the compiler, and nothing of it goes to production.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# First only the files that list the packages. Docker keeps the result of each step, so the packages
# are downloaded again only when one of these files changes, not at every code change.
COPY global.json Directory.Build.props ./
COPY src/WorkOrderHub.Api/WorkOrderHub.Api.csproj src/WorkOrderHub.Api/
RUN dotnet restore src/WorkOrderHub.Api

COPY src/ src/
RUN dotnet publish src/WorkOrderHub.Api -c Release -o /app --no-restore

# Stage 2: run. Only the ASP.NET Core runtime and our finished files.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./

# A normal user, not root. Microsoft's image already has this user and its number in APP_UID.
USER $APP_UID

# The port this image listens on. HTTPS ends before the container (in Azure: at the front door of App Service).
EXPOSE 8080

# No password or key in here: they come in as environment variables when the container starts.
ENTRYPOINT ["dotnet", "WorkOrderHub.Api.dll"]
