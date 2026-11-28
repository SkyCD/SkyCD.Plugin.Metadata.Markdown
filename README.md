# Markdown Document Metadata for SkyCD

Read front matter and document structure, then index an excerpt and show a thumbnail.

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **Markdown Document Metadata**, and install the plugin. Restart SkyCD to load it.

## Supported formats

[Markdown](https://commonmark.org/) and [YAML](https://yaml.org/spec/) front matter.

## Run the tests

Use the .NET 10 SDK and read access to the SkyCD GitHub Packages NuGet source.

    dotnet test tests/SkyCD.Plugin.Metadata.Markdown.Tests/SkyCD.Plugin.Metadata.Markdown.Tests.csproj -c Release

## License

[MIT](LICENSE). The [original SkyCD notice](NOTICE-SkyCD-BSD-2-Clause.txt) accompanies the extracted code.
