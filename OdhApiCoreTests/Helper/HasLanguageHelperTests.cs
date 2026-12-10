// SPDX-FileCopyrightText: NOI Techpark <digital@noi.bz.it>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using DataModel;
using Helper;
using System.Collections.Generic;
using Xunit;

namespace OdhApiCoreTests.Helper
{
    public class HasLanguageHelperTests
    {
        private static SkiAreaLinked CreateSkiArea(List<string>? haslanguage)
        {
            var skiarea = new SkiAreaLinked() { HasLanguage = haslanguage };
            skiarea.Detail.TryAddOrUpdate(
                "de",
                new Detail() { Language = "de", Title = "Skigebiet Nauders" }
            );
            skiarea.ContactInfos.TryAddOrUpdate(
                "de",
                new ContactInfos() { Language = "de", CompanyName = "Skigebiet Nauders" }
            );
            return skiarea;
        }

        [Fact]
        public void Generic_RemovesSentLanguagesWithoutContent()
        {
            var skiarea = CreateSkiArea(
                new List<string> { "de", "it", "en", "nl", "cs", "pl", "fr", "ru" }
            );

            skiarea.CheckMyInsertedLanguages(null);

            Assert.Equal(new List<string> { "de" }, skiarea.HasLanguage);
        }

        [Fact]
        public void Generic_AddsLanguagesWithContent()
        {
            var skiarea = CreateSkiArea(null);
            skiarea.Detail.TryAddOrUpdate("it", new Detail() { Title = "Comprensorio Nauders" });

            skiarea.CheckMyInsertedLanguages(null);

            Assert.Equal(new List<string> { "de", "it" }, skiarea.HasLanguage);
        }

        [Fact]
        public void Generic_RemovesLanguageWithEmptyDetail()
        {
            var skiarea = CreateSkiArea(new List<string> { "de", "en" });
            skiarea.Detail.TryAddOrUpdate("en", new Detail() { Title = "" });

            skiarea.CheckMyInsertedLanguages(null);

            Assert.Equal(new List<string> { "de" }, skiarea.HasLanguage);
            Assert.False(skiarea.Detail.ContainsKey("en"));
        }

        [Fact]
        public void Generic_KeepsLanguagesOutsideAvailableLanguages()
        {
            var skiarea = CreateSkiArea(new List<string> { "de", "ld" });

            skiarea.CheckMyInsertedLanguages(new List<string> { "de", "it", "en" });

            Assert.Equal(new List<string> { "de", "ld" }, skiarea.HasLanguage);
        }
    }
}
