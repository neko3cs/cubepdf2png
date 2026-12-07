# アーキテクチャ

## 全体構成と境界

本システムは Windows x64 環境で単発実行される単一プロセスの CLI アプリケーション（.NET 11）である。

```mermaid
flowchart LR
    subgraph Process["convertpdf2png プロセス (.NET 11 / win-x64)"]
        Entry["起動・構成層<br/>(Program)"]
        Args["引数検証モデル<br/>(CommandLineArgs)"]
        Worker["変換実行層<br/>(Worker / BackgroundService)"]
        Engine["Cube.Pdf.Converter<br/>(Ghostscript ラッパー)"]
    end

    Config["AppSettings.json (任意)"] -.->|"設定読込"| Entry
    Entry -->|"検証"| Args
    Entry -->|"DI 注入・ホスト起動"| Worker
    Worker -->|"引数参照"| Args
    Worker -->|"変換依頼"| Engine
    Engine -->|"PDF 読込 / PNG 書出"| FS["ローカルファイルシステム"]
    Entry -->|"エラー出力"| Console["標準出力 / コンソールログ"]
    Worker -->|"完了ログ出力"| Console
```

### 常に守る不変条件と意図的に存在させないもの

- **ネットワーク境界を越えない**: 外部 API 呼び出し、テレメトリ送信、自動更新チェックなどのネットワーク通信を一切行わない。
- **永続ストアを持たない**: データベース、レジストリ、アプリ固有の状態キャッシュを持たないステートレスな単発実行プロセスとする。
- **入力ファイルの不変性**: 入力 PDF に対して書き込み・移動・削除を行わない。

## 責務と依存方向

### 責務分担

| 層・コンポーネント | 責務 |
| :--- | :--- |
| 起動・構成層 | 引数検証の呼び出しと不正時の即時終了、.NET Generic Host（設定・DI コンテナ・コンソールログ）の構成と起動 |
| 引数検証モデル | コマンドライン引数の検証規則の適用と、検証済みパラメータの不変な保持 |
| 変換実行層 | DI で受け取ったパラメータからの出力パス組み立て、`Cube.Pdf.Converter` を用いた変換実行、完了ログ出力、ホストへの正常停止要求 |

### 依存方向のルールと強制方法

- **許可する依存**:
  - 起動・構成層 → 引数検証モデル、変換実行層、.NET Generic Host 基盤
  - 変換実行層 → 引数検証モデル、`Cube.Pdf.Converter`、ホストライフタイム・ロギング抽象
- **禁止する依存**:
  - 引数検証モデルから `Cube.Pdf.Converter` や .NET Generic Host 基盤への依存（引数検証を外部依存なしで単体テスト可能に保つため）
  - 起動・構成層から `Cube.Pdf.Converter` への直接依存（変換処理の責務を変換実行層へ集約するため）
- **強制方法**:
  - 現時点では単一アセンブリ（`CubePdf2Png.csproj`）で構成されているため、層間の依存方向および不変条件は PR レビューで照合する。将来的に機能規模が拡大してプロジェクトを分割する場合は、プロジェクト参照の方向でコンパイル時に強制する。

## 設計判断と理由（ADR）

### ADR-001: PDF から PNG への変換エンジンに Cube.Pdf.Converter（Ghostscript）を採用

#### ステータス（Status）

Accepted

#### 意思決定内容（Decision）

PDF のラスタライズおよび PNG 出力の実装に、NuGet パッケージ `Cube.Pdf.Converter`（`Cube.Pdf.Ghostscript.ImageConverter`）を採用する。

#### 背景（Context）

.NET 11 の CLI ツールから追加の外部プロセスインストールを前提とせず、C# コード上から単一ページ PDF を高解像度（600 DPI）の PNG へ変換する必要がある。

#### 影響（Consequences）

- 変換ロジック自体の実装・保守コストを最小化でき、用紙サイズ・向きの自動判定や 600 DPI 出力を簡潔に記述できる。
- 一方で、Ghostscript の Windows 向けネイティブライブラリに依存するため、実行環境が Windows x64（`win-x64`）に限定される。
- Apache License 2.0 の著作権表記（CubeSoft, Inc.）を配布物およびドキュメントで維持する必要がある。

#### 他に検討したもの（Alternatives Considered）

- **Ghostscript CLI の直接呼び出し**: 変換オプションの自由度は高いが、利用者端末への Ghostscript 事前インストールやプロセス起動・引数エスケープ管理が必要になる。
- **PDFium 系ライブラリ（PDFtoImage 等）**: クロスプラットフォーム対応の余地があるが、本リポジトリは `Cube.Pdf.Converter` を前提としたプロジェクト構成（`cubepdf2png`）として作成されている。

### ADR-002: .NET Generic Host（BackgroundService）をアプリケーション基盤として採用

#### ステータス（Status）

Accepted

#### 意思決定内容（Decision）

引数検証通過後の変換実行基盤として `Microsoft.Extensions.Hosting`（`Host.CreateDefaultBuilder` および `BackgroundService`）を採用し、設定ファイル（`AppSettings.json`）、DI コンテナ、コンソールロギングを標準ホスト経由で構成する。変換完了後は `IHostApplicationLifetime.StopApplication()` を呼び出してプロセスを終了する。

#### 背景（Context）

ロギング・設定読み込み・依存性注入といった共通基盤を .NET 標準の枠組みで統一し、将来的な設定項目追加やサービス拡張に対応しやすい構造にする必要がある。

#### 影響（Consequences）

- `ILogger<T>` や `AppSettings.json` によるログレベル制御など、.NET 標準の運用機能を追加実装なしで利用できる。
- 単発実行の CLI としては、ホストの起動・終了ログが標準でコンソールに出力され、起動オーバーヘッドやバイナリサイズが素のコンソールアプリより大きくなる。
- Native AOT（`PublishAot=true`）と併用する場合、`Host.CreateDefaultBuilder` 等のリフレクション依存箇所の互換性に継続的な検証が必要になる。

#### 他に検討したもの（Alternatives Considered）

- **ホストを使わない最小構成のコンソールアプリ（`Program.cs` 直接実行）**: 起動が軽量で Native AOT との相性も良いが、DI・構造化ログ・設定読み込みが必要になった際に自前構築または再構成が必要になる。

### ADR-003: .NET Global Tool 配布と Windows x64 向け自己完結・AOT ビルド設定の採用

#### ステータス（Status）

Accepted

#### 意思決定内容（Decision）

パッケージ配布形態として `.NET Tool`（`PackAsTool=true`、`PackageId=convertpdf2png`、`ToolCommandName=convertpdf2png`）を採用し、あわせてプロジェクトファイルに `RuntimeIdentifier=win-x64`、`SelfContained=true`、`PublishSingleFile=true`、`PublishAot=true`、`InvariantGlobalization=true` を設定する。

#### 背景（Context）

.NET 開発者が `dotnet tool install --global convertpdf2png` で手軽に導入できるようにしつつ、単一実行ファイル・高速起動での配布にも対応したい要求がある。

#### 影響（Consequences）

- NuGet Gallery を通じたインストール・バージョンアップが容易になる。
- 一方で、.NET SDK において `PackAsTool=true` と `PublishAot=true` / `PublishSingleFile=true` / `SelfContained=true` は用途（ツールパック vs ネイティブ発行）が異なるプロパティであり、ビルド・パック・発行の組み合わせによって警告や制約が生じる可能性があるため、リリース手順とテストでの継続確認が必要になる。
- `InvariantGlobalization=true` によりカルチャ依存データを省くため、ロケール固有の書式化に依存する処理は記述できない。

#### 他に検討したもの（Alternatives Considered）

- **フレームワーク依存の `.NET Tool` のみに限定**: パッケージ構成が単純で `dotnet pack` との整合も高いが、単体ネイティブバイナリとしての配布はできなくなる。
- **GitHub Releases での単体 EXE 配布のみに限定**: .NET ランタイム未導入環境でも動作するが、`dotnet tool` によるパッケージ管理の利便性を失う。

## 永続化・整合性・移行

- **永続化**: 本ツールはデータベースや独自の設定・状態ファイルを保存しない。出力対象は指定ディレクトリ配下の PNG ファイルのみである。
- **保存・上書きの単位**: `Cube.Pdf.Ghostscript.ImageConverter.Invoke` により出力先パスへ直接書き出す。一時ファイル経由のアトミック置換は行わないため、変換処理の途中で異常終了した場合は不完全な出力ファイルが残る可能性がある。
- **既存ファイルの扱い**: 出力先に同名の PNG ファイルが存在する場合は上書きされる。入力検証で失敗した場合はホストおよび変換エンジンを起動しないため、出力先の既存ファイルは保護される。
- **移行**: 永続データを持たないため、バージョン間のデータ移行手順は不要である。

## 共通実装規約

- **言語・コンパイラ設定**: C# / .NET 11 を使用し、`Nullable=enable`、`ImplicitUsings=enable`、`InvariantGlobalization=true` を有効にする。
- **ファイルパス操作**: `Path.Join`、`Path.GetFileName`、`Path.ChangeExtension` などの `System.IO.Path` API を使用し、区切り文字の直接連結を避ける。
- **引数検証と例外伝播**:
  - 想定されるコマンドライン引数の不備は `TryParse` パターンで真偽値とエラーメッセージとして返し、例外制御に依存しない。
  - 変換処理中の予期しない例外（I/O エラー、PDF 解析エラー等）は握りつぶさず呼び出し元（ホスト）へ伝播させ、エラーログを残して異常終了させる。
- **ロギング**: ホスト起動前の引数検証エラーは標準出力（`Console.WriteLine`）へ出力し、ホスト起動後の処理ログは `ILogger<T>` のコンソールプロバイダ経由で出力する。
- **カルチャ非依存**: `InvariantGlobalization=true` の制約に従い、カルチャ固有のフォーマットや比較に依存する実装を避ける。
- **ライセンス表記**: Apache License 2.0 および依存先（CubeSoft, Inc.）の著作権表記を `LICENSE` およびパッケージメタデータで維持する。

## 非機能の実現方式

| 非機能要件（`requirements.md`） | 実現方式 | 限界・注意点 |
| :--- | :--- | :--- |
| 対応環境（Windows x64 / .NET 11） | `CubePdf2Png.csproj` で `TargetFramework=net11.0`、`RuntimeIdentifier=win-x64`、`PackAsTool=true` および自己完結・AOT 発行プロパティを構成する | `Cube.Pdf.Converter` が Windows 向けネイティブライブラリに依存するため、macOS / Linux では動作しない |
| オフライン完結性・プライバシー | HTTP クライアントやテレメトリ SDK を依存関係に含めず、ローカルファイルシステム I/O のみで完結させる | 実行環境側の OS ログやコンソールログに出力ファイルパスが記録される点は利用者の運用に委ねる |
| データ保全 | 入力 PDF は変換エンジンへ読み取り専用パスとして渡し、引数検証の通過前にホスト・変換処理を起動しない | 出力先に同名 PNG ファイルが存在する場合は確認なしで上書きされる。また変換途中失敗時の部分ファイル削除は行わない |
| ライセンス適合性 | `LICENSE` ファイル、`.csproj` の `PackageLicenseExpression=Apache-2.0`、`README.md` のサードパーティ表記で管理する | 依存パッケージを追加・更新する際は、ライセンス互換性を PR レビューで確認する |
