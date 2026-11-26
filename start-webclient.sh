#!/bin/bash
echo "------------ AAAAAAAAAAA START -------------"



apt-get update
apt-get install -y rsync git

rm -rf /ollama-openapi 
mkdir /ollama-openapi 
rsync -a /workspace/ollama-openapi/.git/ /ollama-openapi/.git/


cd /ollama-openapi/
#git checkout remotes/origin/master -b docker-local-master -f
git clean -f
git reset --hard
git checkout master -b docker-local-master -f
git submodule update
#git checkout msextai001 -b docker-local-msextai001 -f
git reset --hard



cd /ollama-openapi/OllamaOpenApi.WebClient/

ls /ollama-openapi/OllamaOpenApi.WebClient/OllamaOpenApi.WebClient.csproj 

echo dotnet run --project /ollama-openapi/OllamaOpenApi.WebClient/OllamaOpenApi.WebClient.csproj  --urls "http://*:80"
dotnet run --project /ollama-openapi/OllamaOpenApi.WebClient/OllamaOpenApi.WebClient.csproj  --urls "http://*:80"


echo "------------ AAAAAAAAAAA2 START -------------"


