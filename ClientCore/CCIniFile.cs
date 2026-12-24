using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Rampastring.Tools;

namespace ClientCore
{
    public class CCIniFile : IniFile
    {
        private readonly string[] themePaths;

        public CCIniFile(string path) : this(path, ProgramConstants.GetResourcePath(), ProgramConstants.GetBaseResourcePath())
        {
        }

        /// <summary>Reads an INI file without the paths of the client. $THEME_DIR$ is searched in <paramref name="themePaths"/>, in order.</summary>
        public CCIniFile(string path, params string[] themePaths) : base(path, applyBaseIni: false)
        {
            this.themePaths = themePaths;
            ApplyBaseIni();

            foreach (IniSection section in Sections)
            {
                string baseSectionName = section.GetStringValue("$BaseSection", null);

                if (string.IsNullOrWhiteSpace(baseSectionName))
                    continue;

                var baseSection = Sections.Find(s => s.SectionName == baseSectionName);
                if (baseSection == null)
                {
                    Logger.Log($"Base section not found in INI file {path}, section {section.SectionName}, base section name: {baseSectionName}");
                    continue;
                }

                int addedKeyCount = 0;

                foreach (var kvp in baseSection.Keys)
                {
                    if (!section.KeyExists(kvp.Key))
                    {
                        section.Keys.Insert(addedKeyCount, kvp);
                        addedKeyCount++;
                    }
                }
            }
        }

        protected override void ApplyBaseIni()
        {
            string basedOnSetting = GetStringValue("INISystem", "BasedOn", string.Empty);
            if (string.IsNullOrEmpty(basedOnSetting))
                return;

            string[] basedOns = basedOnSetting.Split(',');
            foreach (string basedOn in basedOns)
                ApplyBasedOnIni(basedOn);
        }

        private void ApplyBasedOnIni(string basedOn)
        {
            if (string.IsNullOrEmpty(basedOn))
                return;

            FileInfo baseIniFile;
            if (basedOn.Contains("$THEME_DIR$"))
            {
                // Not every theme has its own copy of the file, and the file itself can't be the base
                string fullPath = SafePath.GetFile(FilePath).FullName;
                List<FileInfo> files = themePaths
                    .Select(themePath => SafePath.GetFile(basedOn.Replace("$THEME_DIR$", themePath)))
                    .Where(file => !file.FullName.Equals(fullPath, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (files.Count == 0)
                    return;

                baseIniFile = files.Find(file => file.Exists) ?? files.Last();
            }
            else
            {
                baseIniFile = SafePath.GetFile(SafePath.GetFileDirectoryName(FilePath), basedOn);
            }

            // Consolidate with the INI file that this INI file is based on
            if (!baseIniFile.Exists)
                Logger.Log(FilePath + ": Base INI file not found! " + baseIniFile.FullName);

            CCIniFile baseIni = new CCIniFile(baseIniFile.FullName, themePaths);
            ConsolidateIniFiles(baseIni, this);
            Sections = baseIni.Sections;
        }
    }
}
