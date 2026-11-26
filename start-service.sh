#!/bin/bash
echo "------------ AAAAAAAAAAA START -------------"

/usr/sbin/sshd -D &

apt-get update
apt-get install -y rsync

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



cd /workspace/
echo dotnet run -v m --project /ollama-openapi/OllamaOpenApi.Service/OllamaOpenApi.Service.csproj --urls "http://*:${OLLAMA_API_PORT}" 
dotnet run -v m --project /ollama-openapi/OllamaOpenApi.Service/OllamaOpenApi.Service.csproj --urls "http://*:${OLLAMA_API_PORT}"


echo "------------ AAAAAAAAAAA2 START -------------"


