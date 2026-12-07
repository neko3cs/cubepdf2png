DOTNET ?= dotnet
CONFIGURATION ?= Release
SOLUTION := src/CubePdf2Png.sln
PROJECT := src/CubePdf2Png.csproj
TEST_PROJECT := tests/CubePdf2Png.Tests/CubePdf2Png.Tests.csproj
NUPKG_DIR ?= nupkg
VERSION ?=

VERSION_ARG := $(if $(VERSION),-p:Version=$(VERSION),)

.DEFAULT_GOAL := help

.PHONY: help clean restore build test audit pack release-prep

help: ## 利用可能なターゲット一覧を表示
	@grep -E '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*?## "}; {printf "  %-14s %s\n", $$1, $$2}'

clean: ## ビルド成果物および nupkg ディレクトリを削除
	$(DOTNET) clean $(SOLUTION) --configuration $(CONFIGURATION)
	rm -rf $(NUPKG_DIR)

restore: ## NuGet パッケージを復元
	$(DOTNET) restore $(SOLUTION)

build: restore ## ソリューションをビルド（決定論的ビルド）
	$(DOTNET) build $(SOLUTION) --configuration $(CONFIGURATION) --no-restore -p:Deterministic=true

test: build ## ユニットテストを実行
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --verbosity normal

audit: ## 依存パッケージの既知の脆弱性を監査
	$(DOTNET) list $(SOLUTION) package --vulnerable --include-transitive

pack: ## NuGet パッケージ（.NET Tool）を生成（Windows x64 向け Native AOT 含む）
	rm -rf $(NUPKG_DIR)
	$(DOTNET) pack $(PROJECT) --configuration Release --no-restore --output $(NUPKG_DIR) -p:Deterministic=true -p:ContinuousIntegrationBuild=true $(VERSION_ARG)

release-prep: ## リリース準備を決定論的に実行（clean -> restore -> build -> test -> pack）
	$(MAKE) clean CONFIGURATION=Release DOTNET="$(DOTNET)" NUPKG_DIR="$(NUPKG_DIR)"
	$(MAKE) restore DOTNET="$(DOTNET)"
	$(MAKE) build CONFIGURATION=Release DOTNET="$(DOTNET)"
	$(MAKE) test CONFIGURATION=Release DOTNET="$(DOTNET)"
	$(MAKE) pack DOTNET="$(DOTNET)" NUPKG_DIR="$(NUPKG_DIR)" VERSION="$(VERSION)"
