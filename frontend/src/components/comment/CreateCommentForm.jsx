import { useState } from "react";
import {
  Alert,
  AlertIcon,
  Box,
  Button,
  Flex,
  FormControl,
  FormHelperText,
  FormLabel,
  HStack,
  Icon,
  Text,
  Textarea,
  useToast,
} from "@chakra-ui/react";
import { FaStar } from "react-icons/fa";
import { scoreLabel } from "./scoreLabels";

const MAX_LENGTH = 2000;

/** 1–10 star picker with hover preview and a word label ("8 · Very good"). */
function ScorePicker({ value, onChange }) {
  const [hover, setHover] = useState(0);
  const shown = hover || value;

  return (
    <Box>
      <Flex wrap="wrap" gap={0.5} onMouseLeave={() => setHover(0)} role="radiogroup" aria-label="Your score from 1 to 10">
        {Array.from({ length: 10 }, (_, i) => {
          const score = i + 1;
          return (
            <Box
              as="button"
              type="button"
              key={score}
              role="radio"
              aria-checked={value === score}
              aria-label={`${score} of 10`}
              p={0.5}
              onMouseEnter={() => setHover(score)}
              onFocus={() => setHover(score)}
              onBlur={() => setHover(0)}
              onClick={() => onChange(value === score ? 0 : score)}
              transition="transform 0.1s"
              _hover={{ transform: "scale(1.15)" }}
            >
              <Icon as={FaStar} boxSize={{ base: 5, md: 6 }} color={score <= shown ? "accent.400" : "gray.200"} />
            </Box>
          );
        })}
      </Flex>
      <Text fontSize="sm" mt={1} color={shown ? "gray.700" : "gray.400"} minH="20px">
        {shown ? `${shown} · ${scoreLabel(shown)}` : "Optional: tap a star to rate"}
        {value > 0 && !hover && (
          <Button variant="link" size="xs" ml={3} onClick={() => onChange(0)}>
            clear
          </Button>
        )}
      </Text>
    </Box>
  );
}

function CreateCommentForm({ propertyId, hasRatedComments, onAddComment, propertyType, propertyLabel = "place", onCancel }) {
  const toast = useToast();
  const [description, setDescription] = useState("");
  const [rating, setRating] = useState(0);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (!description.trim()) {
      setError("Write a few words about your stay.");
      return;
    }

    setError("");
    setLoading(true);
    try {
      await onAddComment({
        description: description.trim(),
        propertyId,
        propertyType,
        userScore: hasRatedComments ? 0 : rating,
      });
      setDescription("");
      setRating(0);
      toast({ title: "Thanks for your review!", status: "success", duration: 3000 });
      onCancel?.();
    } catch (err) {
      setError(err?.message || "Couldn't post your review. Please try again.");
    } finally {
      setLoading(false);
    }
  };

  return (
    <Box as="form" onSubmit={handleSubmit} p={4} borderRadius="xl" bg="gray.50" borderWidth="1px" borderColor="gray.100">
      {!hasRatedComments ? (
        <FormControl mb={4}>
          <FormLabel fontSize="sm" mb={1}>
            Your score
          </FormLabel>
          <ScorePicker value={rating} onChange={setRating} />
        </FormControl>
      ) : (
        <Text fontSize="sm" color="gray.500" mb={4}>
          You’ve already rated this {propertyLabel}. You can still write another review.
        </Text>
      )}

      <FormControl isInvalid={Boolean(error)}>
        <FormLabel fontSize="sm" mb={1}>
          Your review
        </FormLabel>
        <Textarea
          value={description}
          onChange={(e) => {
            setDescription(e.target.value);
            if (error) setError("");
          }}
          placeholder={`What did you like about this ${propertyLabel}? What could be better?`}
          rows={4}
          maxLength={MAX_LENGTH}
          bg="white"
          resize="vertical"
          autoFocus
        />
        <FormHelperText textAlign="right">
          {description.length} / {MAX_LENGTH}
        </FormHelperText>
      </FormControl>

      {error && (
        <Alert status="error" borderRadius="md" mt={3} fontSize="sm">
          <AlertIcon />
          {error}
        </Alert>
      )}

      <HStack justify="flex-end" mt={3} spacing={2}>
        {onCancel && (
          <Button variant="ghost" onClick={onCancel} isDisabled={loading}>
            Cancel
          </Button>
        )}
        <Button type="submit" isLoading={loading} loadingText="Posting…" isDisabled={!description.trim()}>
          Post review
        </Button>
      </HStack>
    </Box>
  );
}

export default CreateCommentForm;
