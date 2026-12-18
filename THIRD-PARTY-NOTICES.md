# Third-party notices

PeritumAI Policy ships the NuGet packages below. Versions and license expressions come from each package's `.nuspec`
in the local NuGet cache; copyright lines come from the upstream license files. Test-only packages are not listed.
The .NET runtime and Windows Desktop runtime are Microsoft components under the MIT license
(https://github.com/dotnet/runtime/blob/main/LICENSE.TXT).

## Desktop app (`Peritum.Policy.App`)

| Package | Version | License | Copyright |
| --- | --- | --- | --- |
| ClosedXML | 0.105.1 | MIT | Copyright (c) 2016 ClosedXML |
| ClosedXML.Parser | 2.0.0 | MIT | Copyright (c) Jan Havlíček (nuspec author; the package has no license file) |
| DocumentFormat.OpenXml | 3.5.1 | MIT | © Microsoft Corporation. All rights reserved. |
| DocumentFormat.OpenXml.Framework | 3.5.1 | MIT | © Microsoft Corporation. All rights reserved. |
| ExcelNumberFormat | 1.1.0 | MIT | Copyright (c) 2017 andersnm |
| Markdig | 1.4.0 | BSD-2-Clause | Copyright (c) 2016-2026, Alexandre Mutel |
| RBush.Signed | 4.0.0 | MIT | Copyright (c) 2017 viceroypenguin; Copyright © 2017-2024 Turning Code, LLC (and others) |
| Scriban | 7.5.0 | BSD-2-Clause | Copyright (c) 2016-2026, Alexandre Mutel |
| SixLabors.Fonts | 1.0.0 | Apache-2.0 | Copyright © Six Labors |
| YamlDotNet | 18.1.0 | MIT | Copyright (c) 2008-2014 Antoine Aubry and contributors |

SixLabors.Fonts 1.0.0 is licensed under Apache-2.0 (later Six Labors versions use a different license; this version does not).
The Apache License 2.0 text is in `LICENSE`.

`Microsoft.Windows.SDK.NET.dll` and `WinRT.Runtime.dll` are Microsoft files that the .NET SDK adds for Windows 10/11 targets
(the C#/WinRT projection, MIT license, https://github.com/microsoft/CsWinRT).

## Command-line tool (`peritum`, source only, not in the installer)

Everything above, plus:

| Package | Version | License | Copyright |
| --- | --- | --- | --- |
| Spectre.Console | 0.57.2 | MIT | Copyright (c) 2020 Patrik Svensson, Phil Scott, Nils Andresen |
| Spectre.Console.Ansi | 0.57.2 | MIT | Copyright (c) 2020 Patrik Svensson, Phil Scott, Nils Andresen |
| Spectre.Console.Cli | 0.57.2 | MIT | Patrik Svensson, Phil Scott, Nils Andresen, Cédric Luthi, Frank Ray |
| System.IO.Packaging | 10.0.2 | MIT | © Microsoft Corporation. All rights reserved. |

## MIT license text

Applies to every package marked MIT above, each with its own copyright line from the table.

```
Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## BSD 2-Clause license text (Markdig, Scriban)

```
Copyright (c) 2016-2026, Alexandre Mutel
All rights reserved.

Redistribution and use in source and binary forms, with or without modification
, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this 
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice, 
   this list of conditions and the following disclaimer in the documentation 
   and/or other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND 
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED 
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE 
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL 
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR 
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER 
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE 
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

## Law and framework texts

The folder `content/sources/` holds official texts. They are not covered by the Apache License. Each
`source.yaml` records the official URL, the download date, the SHA-256 of the downloaded file and the reuse terms.

| Source | Terms |
| --- | --- |
| EU AI Act (Regulation (EU) 2024/1689, consolidated), GDPR (2016/679), NIS2 (2022/2555), DORA (2022/2554) | © European Union, https://eur-lex.europa.eu. Reuse authorised under Commission Decision 2011/833/EU. Only the version published in the Official Journal of the European Union is authentic. A consolidated text is a documentation tool with no legal effect. |
| NIST CSF 2.0, NIST AI RMF 1.0, NIST AI 600-1 | Works of the U.S. Government (NIST), not subject to copyright protection in the United States. |
| California Consumer Privacy Act and CPPA regulations | As published by the California Privacy Protection Agency (cppa.ca.gov). Government edicts are not subject to copyright. The official texts are the California Civil Code and the California Code of Regulations. |
| New York City Local Law 144 of 2021 | As published by the City of New York. Government edicts are not subject to copyright. |

ISO/IEC 27001, 42001 and 23894, the AICPA SOC 2 criteria and the OECD AI Principles appear only as identifiers with
short summaries written for this product. No text from those documents is included. The names belong to their owners.
