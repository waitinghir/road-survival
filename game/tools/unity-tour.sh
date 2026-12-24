#!/bin/bash
# Lets the Unity app play itself from the first start to the last level (see unity/Assets/Scripts/App/Tour.cs).
# Usage: game/tools/unity-tour.sh [folder for the pictures]. Close the project in Unity first.
cd "$(dirname "$0")/../../unity" || exit 1
version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)
export ROAD_TOUR="${1:-$PWD/Tests~/obj/tour}"
mkdir -p "$ROAD_TOUR"
"/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity" -batchmode -projectPath "$PWD" -buildTarget iOS -executeMethod ProjectTools.Tour -logFile "$ROAD_TOUR/tour.log"
code=$?
grep -E 'TOUR_OK|TOUR_FAILED|error CS' "$ROAD_TOUR/tour.log" | sort -u
exit $code
