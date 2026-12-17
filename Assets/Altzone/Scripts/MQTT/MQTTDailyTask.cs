using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Altzone.Scripts.MQTT
{
    [Serializable]
    public class MQTTDailyTaskReserve
    {
        public string _id;
        public int amount;
        public int amountLeft;
        public int timeLimitMinutes;
        public string clan_id;
        public string player_id;
        public string startedAt;
    }

    [Serializable]
    public class MQTTDailyTaskUpdate
    {
        public string _id;
        public int amount;
        public int amountLeft;
        public string clan_id;
        public string player_id;
    }

    [Serializable]
    public class MQTTDailyTaskComplete
    {
        public string _id;
        public int amount;
        public int amountLeft;
        public string clan_id;
        public string player_id;
    }

    [Serializable]
    public class MQTTDailyTaskClanMemberComplete
    {
        public string _id;
        public int coins;
        public int points;
        public string clan_id;
        public string player_id;
    }
    [Serializable]
    public class MQTTDailyTaskClanMilestone
    {
        public MQTTDailyTaskClanMemberComplete task;
        public int[] reachedMilestones;
    }
}
