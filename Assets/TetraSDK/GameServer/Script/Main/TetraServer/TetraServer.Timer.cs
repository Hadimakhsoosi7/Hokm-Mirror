using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Tetra.Core;
using Tetra.Data;

namespace Tetra
{
    public partial class TetraServer
    {
        [Serializable()]
        public class Timer
        {
            private List<KeyValuePair<Action<Timer>, UnityEngine.Object>> OnFinishedTimers = new List<KeyValuePair<Action<Timer>, UnityEngine.Object>>();
            private FlexData FlexData;
            public TimeSpan RemainTime
            {
                get
                {
                    return Time - ElapsedTime;
                }
                set
                {
                    StartTime = ServerTime_utc + (value - Time);
                }
            }
            public TimeSpan ElapsedTime
            {
                get
                {
                    return ServerTime_utc - StartTime;
                }
                set
                {
                    RemainTime = Time - value;
                }
            }
            private string Id { get; set; }
            public DateTime StartTime
            {
                get
                {
                    return DateTime.Parse(FlexData["Start"].asStringDef(ServerTime_utc.ToString()));
                }
                private set
                {
                    FlexData["Start"].asString = value.ToString();
                    IsExist = true;
                }
            }
            public TimeSpan Time
            {
                get
                {
                    return TimeSpan.Parse(FlexData["Time"].asStringDef(TimeSpan.FromSeconds(0).ToString()));
                }
                private set
                {
                    FlexData["Time"].asString = value.ToString();
                    IsExist = true;
                }
            }
            public bool IsFinished { get { return RemainTime.TotalSeconds <= 0; } }
            public bool IsStarted
            {
                get
                {
                    return (ServerTime_utc - StartTime).TotalSeconds >= 0;
                }
            }
            public bool IsExist
            {
                get
                {
                    return FlexData["Exist"].asBool;
                }
                private set
                {
                    FlexData["Exist"].asBool = value;
                }
            }
            public static Timer Get(FlexData FlexData)
            {
                Timer t = new Timer();
                t.FlexData = FlexData;

                t.Id = Util.CalculateMD5Hash(Guid.NewGuid().ToString()).Substring(0, 7);

                return t;
            }

            public Timer SetOnFinished(Action<Timer> OnFinished, UnityEngine.Object target)
            {
                OnFinishedTimers.Add(new KeyValuePair<Action<Timer>, UnityEngine.Object>(OnFinished, target));
                return this;
            }
            public void Reset()
            {
                ElapsedTime = TimeSpan.FromSeconds(0);

                _setTime(Time);
            }
            private void _setTime(TimeSpan timeSpan)
            {
                JObject login_input = new JObject();
                login_input["Id"] = Id;
                login_input["Time"] = timeSpan.ToString();

                Request("Timer.Set", login_input, new Action<ResponseClass>(
                    (ResponseClass login_res) =>
                    {

                    }
                ));

            }
            public void SetTime(TimeSpan Time)
            {
                this.Time = Time;
                Reset();

            }
            public void SetTime(TimeSpan Time, DateTime StartTime)
            {
                SetTime(Time);
                this.StartTime = StartTime;
            }
            public void Finish()
            {
                RemainTime = TimeSpan.FromSeconds(0);
            }
        }
    }
}