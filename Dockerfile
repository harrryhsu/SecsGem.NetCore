FROM mcr.microsoft.com/dotnet/sdk:10.0
WORKDIR /app

# Independent SECS/GEM peer for the e2e tests
COPY SecsGem.NetCore.Test/E2E/requirements.txt /tmp/
RUN apt-get update && apt-get install -y --no-install-recommends python3-venv \
    && python3 -m venv /opt/peer && /opt/peer/bin/pip install --no-cache-dir -r /tmp/requirements.txt
ENV SECSGEM_PYTHON=/opt/peer/bin/python

COPY . ./
RUN dotnet restore
RUN dotnet build -c Release --no-restore
RUN dotnet test SecsGem.NetCore.Test -c Release --no-restore
RUN dotnet pack -c Release --no-restore --no-build -o /sln/artifacts SecsGem.NetCore

ENTRYPOINT ["dotnet", "nuget", "push", "/sln/artifacts/*.nupkg", "--source", "https://api.nuget.org/v3/index.json"]