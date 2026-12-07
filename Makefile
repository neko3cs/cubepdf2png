DOTNET ?= dotnet
CONFIGURATION ?= Release
SOLUTION := src/CubePdf2Png.slnx
PROJECT := src/CubePdf2Png/CubePdf2Png.csproj
TEST_PROJECT := src/CubePdf2Png.Tests/CubePdf2Png.Tests.csproj
NUPKG_DIR ?= nupkg
VERSION ?=

VERSION_ARG := $(if $(VERSION),-p:Version=$(VERSION),)

.DEFAULT_GOAL := help

.PHONY: help clean restore format-check build test test-unit test-integration test-scenario test-scenario-portable test-all audit pack release-prep

help: ## 利用可能なターゲット一覧を表示
	@grep -E '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) | awk 'BEGIN {FS = ":.*?## "}; {printf "  %-22s %s\n", $$1, $$2}'

clean: ## ビルド成果物および nupkg ディレクトリを削除
	$(DOTNET) clean $(SOLUTION) --configuration $(CONFIGURATION)
	rm -rf $(NUPKG_DIR)

restore: ## NuGet パッケージを復元
	$(DOTNET) restore $(SOLUTION)

format-check: restore ## コードフォーマットを検証
	$(DOTNET) format $(SOLUTION) --verify-no-changes --no-restore

build: restore ## ソリューションをビルド（決定論的ビルド）
	$(DOTNET) build $(SOLUTION) --configuration $(CONFIGURATION) --no-restore -p:Deterministic=true

test: test-unit ## ユニットテストを実行（OS 非依存）

test-unit: build ## ユニットテストのみ実行（Category=Unit）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --filter "Category=Unit" --verbosity normal

test-integration: build ## インテグレーションテストを実行（Windows x64 必須）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --filter "Category=Integration" --verbosity normal

test-scenario-portable: build ## OS 非依存の CLI シナリオテストを実行（入力検証系）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --filter "Category=Scenario&Platform!=Windows" --verbosity normal

test-scenario: build ## 全シナリオテストを実行（Windows x64 必須）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --filter "Category=Scenario" --verbosity normal

test-all: build ## 全テスト（Unit / Integration / Scenario）を実行（Windows x64 必須）
	$(DOTNET) test $(TEST_PROJECT) --configuration $(CONFIGURATION) --no-build --verbosity normal

audit: ## 依存パッケージの既知の脆弱性を監査
	$(DOTNET) list $(SOLUTION) package --vulnerable --include-transitive

pack: ## NuGet パッケージ（.NET Tool）を生成（Windows x64 向け Native AOT 含む）
	rm -rf $(NUPKG_DIR)
	$(DOTNET) pack $(PROJECT) --configuration Release --no-restore --output $(NUPKG_DIR) -p:Deterministic=true -p:ContinuousIntegrationBuild=true $(VERSION_ARG)

release-prep: ## リリース準備を決定論的に実行（clean -> restore -> format-check -> build -> test-all -> audit -> pack）
	$(MAKE) clean CONFIGURATION=Release DOTNET="$(DOTNET)" NUPKG_DIR="$(NUPKG_DIR)"
	$(MAKE) restore DOTNET="$(DOTNET)"
	$(MAKE) format-check DOTNET="$(DOTNET)"
	$(MAKE) build CONFIGURATION=Release DOTNET="$(DOTNET)"
	$(MAKE) test-all CONFIGURATION=Release DOTNET="$(DOTNET)"
	$(MAKE) audit DOTNET="$(DOTNET)"
	$(MAKE) pack DOTNET="$(DOTNET)" NUPKG_DIR="$(NUPKG_DIR)" VERSION="$(VERSION)"
