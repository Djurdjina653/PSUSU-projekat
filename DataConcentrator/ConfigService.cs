using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace DataConcentrator
{
    /// <summary>
    /// Ravni (flat) DTO koji opisuje jedan tag - koristi se za export/import konfiguracije u JSON formatu
    /// (dodatna funkcionalnost).
    /// </summary>
    [DataContract]
    public class TagDto
    {
        [DataMember] public string TagType { get; set; }
        [DataMember] public string Name { get; set; }
        [DataMember] public string Description { get; set; }
        [DataMember] public string IOAddress { get; set; }
        [DataMember] public int ScanTime { get; set; }
        [DataMember] public bool OnScan { get; set; }
        [DataMember] public double LowLimit { get; set; }
        [DataMember] public double HighLimit { get; set; }
        [DataMember] public string Units { get; set; }
        [DataMember] public double InitialValue { get; set; }
        [DataMember] public double Deadband { get; set; }
        [DataMember] public double Hysteresis { get; set; }
    }

    /// <summary>
    /// Export/import konfiguracije svih tagova u JSON formatu (dodatna funkcionalnost br. 6).
    /// </summary>
    public static class ConfigService
    {
        public static void Export(string path, IEnumerable<Tag> tags)
        {
            var dtos = tags.Select(ToDto).ToList();

            var serializer = new DataContractJsonSerializer(typeof(List<TagDto>));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, dtos);
                File.WriteAllText(path, Encoding.UTF8.GetString(ms.ToArray()));
            }

            Logger.Log(TraceFlags.ImportExport, $"Konfiguracija eksportovana u {path}");
        }

        public static List<Tag> Import(string path)
        {
            var serializer = new DataContractJsonSerializer(typeof(List<TagDto>));

            List<TagDto> dtos;
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(File.ReadAllText(path))))
            {
                dtos = (List<TagDto>)serializer.ReadObject(ms);
            }

            var tags = dtos.Select(FromDto).ToList();

            Logger.Log(TraceFlags.ImportExport, $"Konfiguracija importovana iz {path}");

            return tags;
        }

        private static TagDto ToDto(Tag tag)
        {
            var dto = new TagDto
            {
                TagType = tag.Type.ToString(),
                Name = tag.Name,
                Description = tag.Description,
                IOAddress = tag.IOAddress
            };

            if (tag is IInputTag input)
            {
                dto.ScanTime = input.ScanTime;
                dto.OnScan = input.OnScan;
            }

            if (tag is IOutputTag output)
            {
                dto.InitialValue = output.InitialValue;
            }

            if (tag is IAnalogTag analog)
            {
                dto.LowLimit = analog.LowLimit;
                dto.HighLimit = analog.HighLimit;
                dto.Units = analog.Units;
            }

            if (tag is AnalogInput ai)
            {
                dto.Deadband = ai.Deadband;
                dto.Hysteresis = ai.Hysteresis;
            }

            return dto;
        }

        private static Tag FromDto(TagDto dto)
        {
            Tag tag;

            switch (dto.TagType)
            {
                case "AI":
                    tag = new AnalogInput
                    {
                        ScanTime = dto.ScanTime,
                        OnScan = dto.OnScan,
                        LowLimit = dto.LowLimit,
                        HighLimit = dto.HighLimit,
                        Units = dto.Units,
                        Deadband = dto.Deadband,
                        Hysteresis = dto.Hysteresis
                    };
                    break;

                case "AO":
                    tag = new AnalogOutput
                    {
                        LowLimit = dto.LowLimit,
                        HighLimit = dto.HighLimit,
                        Units = dto.Units,
                        InitialValue = dto.InitialValue
                    };
                    break;

                case "DI":
                    tag = new DigitalInput
                    {
                        ScanTime = dto.ScanTime,
                        OnScan = dto.OnScan
                    };
                    break;

                case "DO":
                    tag = new DigitalOutput
                    {
                        InitialValue = dto.InitialValue
                    };
                    break;

                default:
                    throw new InvalidDataException($"Nepoznat tip taga u konfiguraciji: {dto.TagType}");
            }

            tag.Name = dto.Name;
            tag.Description = dto.Description;
            tag.IOAddress = dto.IOAddress;

            return tag;
        }
    }
}
