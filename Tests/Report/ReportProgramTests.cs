/*
 * QUANTCONNECT.COM - Democratizing Finance, Empowering Individuals.
 * Lean Algorithmic Trading Engine v2.0. Copyright 2014 QuantConnect Corporation.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
*/

using System;
using System.IO;
using NUnit.Framework;
using QuantConnect.Configuration;
using QuantConnect.Logging;
using ReportProgram = QuantConnect.Report.Program;

namespace QuantConnect.Tests.Report
{
    [TestFixture]
    public class ReportDestinationTests
    {
        [TestCase("report.html", "report.pdf")]
        [TestCase("report.HTML", "report.pdf")]
        [TestCase("my-report", "my-report.pdf")]
        [TestCase(".report", ".report.pdf")]
        [TestCase("report.html.backtest.html", "report.html.backtest.pdf")]
        [TestCase("my.html reports/report.html", "my.html reports/report.pdf")]
        [TestCase("report.htm", "report.pdf")]
        [TestCase("report.pdf", "report.pdf.pdf")]
        [TestCase("report.PDF", "report.PDF.pdf")]
        public void DerivesPdfNameFromFinalExtension(string destination, string expected)
        {
            Assert.AreEqual(expected, ReportProgram.GetPdfDestination(destination));
        }
    }

    [TestFixture, NonParallelizable, Platform("Linux")]
    public class ReportProgramTests
    {
        private string _directory;
        private string _path;
        private ILogHandler _logHandler;
        private bool _debuggingEnabled;

        [SetUp]
        public void SetUp()
        {
            _logHandler = Log.LogHandler;
            _debuggingEnabled = Log.DebuggingEnabled;
            _path = Environment.GetEnvironmentVariable("PATH");
            _directory = Directory.CreateTempSubdirectory("report program ").FullName;
        }

        [TearDown]
        public void TearDown()
        {
            Config.Reset();
            Log.LogHandler = _logHandler;
            Log.DebuggingEnabled = _debuggingEnabled;
            Environment.SetEnvironmentVariable("PATH", _path);
            Environment.ExitCode = 0;
            Directory.Delete(_directory, true);
        }

        [Test]
        public void ConvertsToPdfDestinationContainingSpaces()
        {
            var argumentsFile = SetUpConverter(0);
            var reportDirectory = Directory.CreateDirectory(Path.Combine(_directory, "my reports")).FullName;
            var destination = Path.Combine(reportDirectory, "report.HTML");
            Config.Set("backtest-data-source-file", Path.Combine("TestData", "test_report_data.json"));
            Config.Set("live-data-source-file", "");
            Config.Set("report-destination", destination);
            Config.Set("report-format", "PDF");
            Config.Set("close-automatically", "true");

            ReportProgram.Main(Array.Empty<string>());

            Assert.IsTrue(File.Exists(destination));
            CollectionAssert.AreEqual(
                new[] { "--server-args=-screen 0, 1600x1200x24+32", "wkhtmltopdf", destination, Path.Combine(reportDirectory, "report.pdf") },
                File.ReadAllLines(argumentsFile));
            Assert.AreEqual(0, Environment.ExitCode);
        }

        [TestCase("report", "report.pdf", 0, 0)]
        [TestCase("report.PDF", "report.PDF.pdf", 7, 1)]
        public void UsesTemporaryHtmlInput(string fileName, string pdfFileName, int converterExitCode, int expectedExitCode)
        {
            var argumentsFile = SetUpConverter(converterExitCode);
            var destination = Path.Combine(_directory, fileName);
            const string html = "<html><body>Report</body></html>";

            ReportProgram.WriteReport(html, destination, "PDF");

            var arguments = File.ReadAllLines(argumentsFile);
            Assert.AreEqual(4, arguments.Length);
            Assert.AreEqual(_directory, Path.GetDirectoryName(arguments[2]));
            Assert.AreEqual(".html", Path.GetExtension(arguments[2]));
            Assert.AreEqual(Path.Combine(_directory, pdfFileName), arguments[3]);
            Assert.AreEqual(html, File.ReadAllText(Path.Combine(_directory, "input.txt")));
            Assert.AreEqual(html, File.ReadAllText(destination));
            Assert.IsFalse(File.Exists(arguments[2]));
            Assert.AreEqual(expectedExitCode, Environment.ExitCode);
        }

        private string SetUpConverter(int exitCode)
        {
            var argumentsFile = Path.Combine(_directory, "arguments.txt");
            var converter = Path.Combine(_directory, "xvfb-run");
            File.WriteAllText(converter, $"#!/bin/sh\nset -e\nprintf '%s\\n' \"$@\" > '{argumentsFile}'\n" +
                $"cat \"$3\" > '{_directory}/input.txt'\nexit {exitCode}\n");
            File.SetUnixFileMode(converter, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            Environment.SetEnvironmentVariable("PATH", $"{_directory}{Path.PathSeparator}{_path}");
            return argumentsFile;
        }
    }
}
