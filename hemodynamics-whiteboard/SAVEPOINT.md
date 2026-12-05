# Hemodynamics Whiteboard: savepoint

Published artifact: https://claude.ai/artifact/AejzvhPkeDNL4E8McGpyqT
Artifact version at this savepoint: 1796428942-8207

The page is a single file, index.html. It loads three.js r128 from cdnjs for the 3D heart.

At this savepoint the 3D coronary anatomy has been checked against the user's reference diagrams and the front, left and posterior views of the Sketchfab model:
- LAD near the left heart border, with diagonals.
- Circumflex wrapping to the back, with three obtuse marginals.
- RCA down the right border, with conus, SA nodal, right ventricular and acute marginal branches.
- PDA, with side branches, and a posterolateral branch.

Since the first savepoint:
- Grid-paper background. Every diagram and text block sits on a solid card.
- Sun and moon buttons switch between light and dark mode. The choice is remembered.
- Cardiac output tree, based on the hemodynamics deck:
  - It follows CO = HR × SV, splitting into preload (CVP, PCWP, SVV), contractility and afterload (SVR, PVR).
  - MAP and SvO₂ are linked to CO.
  - A live "Why?" chain explains what is driving the numbers.
  - Each box can be tapped for causes, fixes and "Try" buttons.
- Head to toe: an "organs complain in order" strip (first, then, last).
