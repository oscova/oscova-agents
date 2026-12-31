<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/branding/oscova-silver.svg" />
    <img src="assets/branding/oscova-ink.svg" alt="Oscova のロゴ" width="112" />
  </picture>
</p>

<h1 align="center">Oscova Agents：自分のパスワードで暗号化されたプライベートな AI エージェント OS</h1>

<p align="center">
  <strong>プライベートな AI エージェント。標準で暗号化。</strong><br />
  家庭にもオフィスにも。自分のハードウェアで動かせます。
</p>

<p align="center">
  <a href="README.md">English</a> ·
  <a href="README.zh-CN.md">简体中文</a> ·
  <strong>日本語</strong> ·
  <a href="README.pt-BR.md">Português (Brasil)</a> ·
  <a href="README.es.md">Español</a>
</p>

<p align="center">
  <a href="https://oscova.ai">ウェブサイト</a> ·
  <a href="https://oscova.ai/docs/">ドキュメント（英語）</a>
</p>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/screenshots/oscova-avatar-and-chat-nightfall.webp" />
    <img src="assets/screenshots/oscova-avatar-and-chat-paper-lake.webp" alt="Oscova のチャット画面の横に表示された Oscova Avatar Engine のアバター" />
  </picture>
</p>

<p align="center">
  <a href="https://youtu.be/K1Q4p3Ner5M">YouTube で紹介動画を見る（英語）</a>
</p>

このページは英語版 README の内容を短くまとめた日本語訳です。記述が異なる場合は、[英語版 README](README.md) を正とします。

## Oscova Agents とは

Oscova Agents はプライベートな AI エージェント OS です。エージェントのチャット、メモリ、指示、設定は、あなただけが持つ Vault Password で暗号化されます。Egress Audit には、自分のマシンから外部への呼び出しがすべて表示されます。Oscova Agents は、自宅でもオフィスでも、自分のハードウェア上で動作し、Ollama などでローカルモデルを動かせます。Windows では、無料の Oscova Avatar Engine アプリを使うと、エージェントにリアルな 3D アバターを付けられ、そのアバターが画面上で話します。

エージェントは常駐サービスとして動作します。寝ている間もスケジュールされたタスクを実行し、自分のネットワーク内のどのブラウザーからでもエージェントの応答を受け取れます。家庭やオフィスでは、一人ひとりが自分のアカウントでサインインし、専用のエージェント、タスク、会話を利用できます。ロールに対応し、使えるツールはエージェントごとに設定できます。

## Vault Password で暗号化

各エージェントのチャット、ツール呼び出し、タスク実行、メモリは、あなたの Vault Password で暗号化された状態でディスクに保存されます。エージェントとタスクの定義、設定、保存した API キーも暗号化されます。ベクトルデータベースも暗号化されます。Incognito チャットはディスクに一切書き込まれません。

## マシンの外に出るもの

標準はローカルモデルです。Ollama、LM Studio、LLamaSharp、Foundry Local のほか、自分のマシンやネットワーク上で OpenAI 互換 API を提供するサーバーなら、どれでも使えます。クラウドプロバイダーは自分で有効にした場合だけ使われ、Egress Audit はデータがマシンの外に出た記録をすべて一覧表示します。**Fetch models** は公開カタログ models.dev をダウンロードすることもありますが、そのリクエストにアカウント、キー、チャットの内容は含まれません。Oscova は利用統計もクラッシュレポートも送信しません。

自分で確かめられます。[マシンの外に何も出ていないことを確認する](https://oscova.ai/docs/articles/user-guide/settings-and-admin/verify-nothing-leaves.html)（英語）に、キャプチャ用のコマンドと、表示されるはずのホストが載っています。

## Windows、macOS、Linux に Oscova をインストールする

Oscova は Windows、macOS、Linux で動作し、.NET SDK 10 以降が必要です。必要な場合は、インストーラーが .NET 10 をインストールするかどうかを確認します。インターフェースは 10 言語に対応していますが、日本語は含まれていません。英語またはほかの対応言語でご利用ください。

**Windows（PowerShell）**

```powershell
irm https://oscova.ai/install.ps1 | iex
```

**macOS と Linux**

```bash
curl -fsSL https://oscova.ai/install.sh | bash
```

または、.NET で `oscova` CLI を直接インストールします。

```bash
dotnet tool install --global Oscova.Agents.App
```

次に Oscova を起動します。

```bash
oscova start
```

Avatar Engine は現在 Windows で動作します。`oscova avatar install` でインストールできます。

セットアップ、エージェント、タスク、プライバシー、管理については[ドキュメント](https://oscova.ai/docs/)（英語）をご覧ください。全機能の一覧、プラグイン、ビルド手順は[英語版 README](README.md) にあります。

⭐ **Oscova のリポジトリにスターを付け、Watch で通知を受け取りましょう**。新しいアバター、プラグイン、フレームワークの変更、アップデートを見逃しません。

Oscova Agents はオープンソースです。
